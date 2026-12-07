using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class DbSeederTests
{
    private static ShopFlowDbContext Open() => new(new DbContextOptionsBuilder<ShopFlowDbContext>()
        .UseNpgsql("Host=localhost;Port=5434;Database=shopflow_test;Username=shopflow_test;Password=local_test_only").Options);

    private static IConfiguration Config(string? email, string? password, string? name = "Seed Admin") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SeedAdmin:Email"] = email, ["SeedAdmin:Password"] = password, ["SeedAdmin:FullName"] = name
        }).Build();

    [Fact]
    public async Task Seed_CreatesHashedAdminAndCart_RepeatPreservesCredentialsAndCatalog()
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var email = $"seed-{Guid.NewGuid():N}@example.com";
        var hasher = new PasswordHasher<User>();
        await DbSeeder.SeedAsync(db, Config($" {email.ToUpperInvariant()} ", "Seed-password-123!"), hasher);
        db.ChangeTracker.Clear();
        var admin = await db.Users.Include(u => u.Cart).SingleAsync(u => u.NormalizedEmail == email);
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.NotNull(admin.Cart);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(admin, admin.PasswordHash, "Seed-password-123!"));
        var originalHash = admin.PasswordHash;
        var product = await db.Products.SingleAsync(p => p.Sku == "DEMO75-BLK-LIN");
        product.Stock = 7;
        product.Price = 123456m;
        await db.SaveChangesAsync();
        Assert.Equal(0, await DbSeeder.SeedAsync(db, Config(email, "Changed-password-456!", "Changed Name"), hasher));
        db.ChangeTracker.Clear();
        admin = await db.Users.SingleAsync(u => u.NormalizedEmail == email);
        Assert.Equal(originalHash, admin.PasswordHash);
        Assert.Equal("Seed Admin", admin.FullName);
        Assert.Equal(1, await db.Carts.CountAsync(c => c.UserId == admin.Id));
        product = await db.Products.SingleAsync(p => p.Sku == "DEMO75-BLK-LIN");
        Assert.Equal(7, product.Stock);
        Assert.Equal(123456m, product.Price);
    }

    [Fact]
    public async Task Seed_ExistingCustomerIsNotPromotedOrChanged()
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var email = $"seed-{Guid.NewGuid():N}@example.com";
        var customer = new User { Email = email, NormalizedEmail = email, FullName = "Existing Customer", Role = UserRole.Customer, PasswordHash = "existing-hash" };
        db.Users.Add(customer);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => DbSeeder.SeedAsync(db, Config(email, "Seed-password-123!"), new PasswordHasher<User>()));
        db.ChangeTracker.Clear();
        var saved = await db.Users.SingleAsync(u => u.NormalizedEmail == email);
        Assert.Equal(UserRole.Customer, saved.Role);
        Assert.Equal("existing-hash", saved.PasswordHash);
    }

    [Theory]
    [InlineData("admin@example.com", "")]
    [InlineData("", "Valid-password-123!")]
    [InlineData("invalid", "Valid-password-123!")]
    [InlineData("admin@example.com", "short")]
    public async Task Seed_InvalidConfigDoesNotWrite(string email, string password)
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var before = await db.Users.CountAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => DbSeeder.SeedAsync(db, Config(email, password), new PasswordHasher<User>()));
        Assert.Equal(before, await db.Users.CountAsync());
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Seed_WithoutAdminConfigDoesNotCreateUser()
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var before = await db.Users.CountAsync();
        await DbSeeder.SeedAsync(db, Config(null, null), new PasswordHasher<User>());
        Assert.Equal(before, await db.Users.CountAsync());
        Assert.True(await db.Products.AnyAsync(p => p.Sku == "DEMO75-BLK-LIN"));
    }
}
