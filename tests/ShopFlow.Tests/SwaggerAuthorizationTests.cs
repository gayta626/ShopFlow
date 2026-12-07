using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class SwaggerAuthorizationTests
{
    [Fact]
    public async Task Document_RequiresBearerOnlyForProtectedOperations_AndRolesRemainEnforced()
    {
        var host = new PurchaseApiHost { EnvironmentName = "Development" };
        try
        {
            await host.InitializeAsync();
            var document = await host.Client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
            var scheme = document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
            Assert.Equal("http", scheme.GetProperty("type").GetString());
            Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
            var paths = document.GetProperty("paths");
            foreach (var (path, method) in new[] { ("/api/auth/me", "get"), ("/api/auth/admin-check", "get"), ("/api/admin/products", "get"), ("/api/cart/items", "get"), ("/api/orders", "post"), ("/api/chat", "post") })
                Assert.True(paths.GetProperty(path).GetProperty(method).GetProperty("security")[0].TryGetProperty("Bearer", out _));
            foreach (var (path, method) in new[] { ("/api/auth/login", "post"), ("/api/auth/register", "post"), ("/api/products", "get"), ("/api/categories", "get") })
            {
                var operation = paths.GetProperty(path).GetProperty(method);
                Assert.True(!operation.TryGetProperty("security", out var security) || security.GetArrayLength() == 0);
            }
            using var missing = await host.Send(HttpMethod.Get, "/api/auth/admin-check");
            using var customer = await host.Send(HttpMethod.Get, "/api/auth/admin-check", host.Token(1));
            using var admin = await host.Send(HttpMethod.Get, "/api/auth/admin-check", host.Token(1, "Admin"));
            Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);
            Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        }
        finally { await host.DisposeAsync(); }
    }

    [Fact]
    public async Task Production_DoesNotExposeOpenApiDocumentOrSwaggerUi()
    {
        var host = new PurchaseApiHost { EnvironmentName = "Production" };
        try
        {
            await host.InitializeAsync();
            using var document = await host.Client.GetAsync("/openapi/v1.json");
            using var ui = await host.Client.GetAsync("/swagger/index.html");
            Assert.Equal(HttpStatusCode.NotFound, document.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, ui.StatusCode);
        }
        finally { await host.DisposeAsync(); }
    }
}
