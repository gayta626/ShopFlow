using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens; // Cung cấp TokenValidationParameters và SymmetricSecurityKey để kiểm tra JWT.
using System.Security.Claims; // Cung cấp ClaimTypes để chỉ định claim chứa role.
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Repositories;
using ShopFlow.Api.Services;
using System.Text.Json.Serialization;
using Microsoft.Extensions.FileProviders;
using System.ComponentModel;
using ShopFlow.Api.Infrastructure;

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using PayOS;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddDbContext<ShopFlowDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors
                    .Select(error => error.Exception is not null || string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Giá trị không hợp lệ." : error.ErrorMessage).ToArray());
            return ApiProblem.ToResult(ApiProblem.CreateValidation(context.HttpContext, errors));
        };
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(allowIntegerValues: false));
    });
// Cấu hình cách xác thực JWT do ShopFlow cấp.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme) // Chọn Bearer làm cách xác thực mặc định.
    .AddJwtBearer(options => // options là đối tượng cấu hình; phần trong { } thiết lập cách kiểm tra token.
    {
        var keyBase64 = builder.Configuration["Jwt:Key"] // Đọc cùng key Base64 mà JwtTokenService dùng để ký token.
            ?? throw new InvalidOperationException("Thiếu cấu hình JWT key."); // Dừng với lỗi rõ ràng nếu không có key.
        var keyBytes = Convert.FromBase64String(keyBase64); // Chuyển chuỗi Base64 thành byte giống lúc ký.
        if (keyBytes.Length < 32) // HS256 cần key ít nhất 32 byte.
            throw new InvalidOperationException("JWT key phải có ít nhất 32 byte."); // Không chấp nhận key quá ngắn.

        options.MapInboundClaims = false; // Giữ nguyên tên claim, ví dụ sub, khi đưa vào User.
        options.TokenValidationParameters = new TokenValidationParameters // Tạo bộ quy tắc kiểm tra token.
        {
            ValidateIssuerSigningKey = true, // Bật kiểm tra signing key.
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes), // Dùng key dạng byte để kiểm tra chữ ký.
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 }, // Chỉ chấp nhận thuật toán HS256 giống bên cấp token.
            ValidateIssuer = true, // Kiểm tra bên phát hành token.
            ValidIssuer = builder.Configuration["Jwt:Issuer"], // Issuer phải khớp cấu hình dùng lúc cấp token.
            ValidateAudience = true, // Kiểm tra đối tượng nhận token.
            ValidAudience = builder.Configuration["Jwt:Audience"], // Audience phải khớp cấu hình dùng lúc cấp token.
            ValidateLifetime = true, // Kiểm tra thời gian hiệu lực của token.
            RequireExpirationTime = true, // Bắt buộc token phải có thời điểm hết hạn.
            RequireSignedTokens = true, // Bắt buộc token phải được ký.
            ClockSkew = TimeSpan.Zero, // Không cộng thời gian dung sai khi kiểm tra hạn token.
            NameClaimType = "sub", // Dùng sub (UserId) làm User.Identity.Name.
            RoleClaimType = ClaimTypes.Role // Đọc role từ đúng loại claim mà JwtTokenService đã tạo.
        }; // Kết thúc bộ quy tắc kiểm tra.
    }); // Kết thúc cấu hình Bearer và lời gọi đăng ký dịch vụ.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Dán accessToken từ Login, không thêm tiền tố Bearer."
        };
        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, cancellationToken) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
            });
        }
        return Task.CompletedTask;
    });
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ProductsService>();
builder.Services.AddScoped<ICartRepository, CartRepository>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<PayOsService>();
builder.Services.AddSingleton<PayOSClient>(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var clientId = configuration["PAYOS_CLIENT_ID"];
    var apiKey = configuration["PAYOS_API_KEY"];
    var checksumKey = configuration["PAYOS_CHECKSUM_KEY"];

    if (string.IsNullOrWhiteSpace(clientId) ||
        string.IsNullOrWhiteSpace(apiKey) ||
        string.IsNullOrWhiteSpace(checksumKey))
        throw new InvalidOperationException("Thiếu cấu hình kết nối payOS.");

    return new PayOSClient(clientId, apiKey, checksumKey);
});
builder.Services.AddScoped<IProductImageRepository, ProductImageRepository>();
builder.Services.AddScoped<IProductImageStorage, LocalProductImageStorage>();
builder.Services.AddScoped<ProductImageService>();
builder.Services.AddScoped<StorePolicyService>();
builder.Services.AddScoped<GeminiService>();
builder.Services.AddScoped<ChatToolDispatcher>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IChatQuotaRepository, ChatQuotaRepository>();
builder.Services.AddScoped<ChatQuotaService>();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("auth", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ip,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
    options.OnRejected = async (context, cancellationToken) =>
{
    var httpContext = context.HttpContext;

    if (context.Lease.TryGetMetadata(
        MetadataName.RetryAfter, out var retryAfter))
    {
        var seconds = Math.Max(
            1, (int)Math.Ceiling(retryAfter.TotalSeconds));

        httpContext.Response.Headers["Retry-After"] =
            seconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
    }

    var problem = ApiProblem.Create(
        httpContext,
        status: 429,
        code: "RATE_LIMITED",
        title: "Quá nhiều yêu cầu",
        detail: "Bạn đã gửi quá nhiều yêu cầu đăng nhập hoặc đăng ký. Vui lòng thử lại sau.");

    await ApiProblem.WriteAsync(httpContext, problem);
};
});
var app = builder.Build();

if (args.Contains("--seed"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ShopFlowDbContext>();
    var savedEntries = await DbSeeder.SeedAsync(db, builder.Configuration,
        scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>());
    Console.WriteLine(savedEntries == 0
        ? "Không có thay đổi: dữ liệu mẫu đã tồn tại, không ghi đè."
        : $"Seed hoàn tất: đã lưu {savedEntries} bản ghi mới.");

    return;
}
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "ShopFlow API v1");
    });
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    SuppressDiagnosticsCallback = _ => true
});
app.UseStatusCodePages(context => ApiProblem.WriteAsync(context.HttpContext,
    ApiProblem.Create(context.HttpContext, context.HttpContext.Response.StatusCode)));

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

var configuredImagePath = app.Configuration["ProductImages:StoragePath"];
if (string.IsNullOrWhiteSpace(configuredImagePath))
    throw new InvalidOperationException("Chưa cấu hình thư mục lưu ảnh.");

var imageStoragePath = Path.GetFullPath(configuredImagePath, app.Environment.ContentRootPath);
Directory.CreateDirectory(imageStoragePath);
var imageFileProvider = new PhysicalFileProvider(imageStoragePath);
app.Lifetime.ApplicationStopped.Register(imageFileProvider.Dispose);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = imageFileProvider,
    RequestPath = "/images/products"
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication(); // Kiểm tra token và đưa danh tính vào User trước khi kiểm tra quyền.
app.UseAuthorization(); // Kiểm tra User có đáp ứng yêu cầu truy cập endpoint hay không.

app.MapControllers();

// Unknown API/image URLs must remain 404 instead of receiving the React page.
app.MapFallback("/api/{**path}", context => ApiProblem.WriteAsync(context,
    ApiProblem.Create(context, StatusCodes.Status404NotFound)));
app.MapFallback("/images/{**path}", context => ApiProblem.WriteAsync(context,
    ApiProblem.Create(context, StatusCodes.Status404NotFound)));
app.MapFallbackToFile("index.html");

app.Run();
