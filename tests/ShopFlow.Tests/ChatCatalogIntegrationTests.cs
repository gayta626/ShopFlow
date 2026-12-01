using Microsoft.EntityFrameworkCore;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Repositories;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class ChatCatalogIntegrationTests
{
    [Fact]
    public async Task SearchAndDetails_RespectPriceFlagsLayoutAvailabilityAndMissingSpecs()
    {
        await using var db = new ShopFlowDbContext(new DbContextOptionsBuilder<ShopFlowDbContext>()
            .UseNpgsql("Host=localhost;Port=5434;Database=shopflow_test;Username=shopflow_test;Password=local_test_only").Options);
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var tag = Guid.NewGuid().ToString("N");
        var category = new Category { Name = "75% Chat " + tag, NormalizedName = "75% CHAT " + tag };
        Product Make(int index, decimal price, Connectivity flags, long stock = 10, bool active = true) => new()
        {
            Category = category, Sku = $"CHAT-{tag}-{index}", Name = "Test keyboard " + index,
            Brand = "ChatFixture", Color = "Black", Price = price, Stock = stock, IsActive = active,
            SwitchType = SwitchType.Linear, Connectivity = flags, IsHotSwappable = null
        };
        var wired = Make(1, 1000000, Connectivity.Wired);
        var bluetooth = Make(2, 1500000, Connectivity.Wired | Connectivity.Bluetooth);
        var soldOut = Make(3, 1200000, Connectivity.Bluetooth, 0);
        var inactive = Make(4, 1200000, Connectivity.Bluetooth, 10, false);
        db.Products.AddRange(wired, bluetooth, soldOut, inactive);
        await db.SaveChangesAsync();
        var service = new ProductsService(new ProductRepository(db), new CategoryRepository(db));
        var initial = await service.SearchForChatAsync(new() { CategoryId = category.Id, MinPrice = 1000000, MaxPrice = 2000000 }, default);
        Assert.Equal(new[] { wired.Id, bluetooth.Id }, initial.Select(p => p.Product.Id));
        var filtered = await service.SearchForChatAsync(new() { CategoryId = category.Id, MinPrice = 1000000,
            MaxPrice = 1500000, Connectivity = (Connectivity)3, Layout = "75%", Query = "chatfixture" }, default);
        Assert.Equal(bluetooth.Id, Assert.Single(filtered).Product.Id);
        Assert.Empty(await service.SearchForChatAsync(new() { CategoryId = category.Id, MaxPrice = 1000 }, default));
        Assert.Null(await service.GetDetailsForChatAsync(inactive.Id, default));
        var details = await service.GetDetailsForChatAsync(soldOut.Id, default);
        Assert.Equal(0, details!.Product.Stock);
        Assert.Null(details.Product.IsHotSwappable);
        await transaction.RollbackAsync();
    }
}
