using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Exceptions;
using ShopFlow.Api.Repositories;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class CategoryAcceptanceIntegrationTests
{
    [Fact]
    public async Task ConcurrentCategoryCreation_UniqueConstraintMapsToBusinessConflict()
    {
        await using var data = new PurchaseTestData();
        await data.SeedAsync(quantity: 0);
        var name = "Unique-" + Guid.NewGuid().ToString("N");
        var gate = new PurchaseSaveGate(2);
        try
        {
            await using var first = data.Open(gate);
            await using var second = data.Open(gate);
            var errors = await Task.WhenAll(
                Record.ExceptionAsync(() => new CategoryService(new CategoryRepository(first)).CreateAsync(new() { Name = name })),
                Record.ExceptionAsync(() => new CategoryService(new CategoryRepository(second)).CreateAsync(new() { Name = name.ToUpperInvariant() })));
            Assert.Equal(2, gate.Arrivals);
            Assert.Single(errors, e => e is null);
            Assert.IsType<CategoryAlreadyExistsException>(Assert.Single(errors, e => e is not null));
            await using var verify = data.Open();
            Assert.Equal(1, await verify.Categories.CountAsync(c => c.NormalizedName == name.ToLowerInvariant()));
        }
        finally
        {
            await using var cleanup = data.Open();
            await cleanup.Categories.Where(c => c.NormalizedName == name.ToLowerInvariant()).ExecuteDeleteAsync();
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ProductArrivalDuringCategoryOperation_PreservesRelationshipAndRequiresFutureConfirmation(bool rename, bool create)
    {
        await using var data = new PurchaseTestData();
        await data.SeedAsync(quantity: 0);
        var name = "Arrival-" + Guid.NewGuid().ToString("N");
        var sku = "NEW-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        var arrivingProductId = data.Products[0].Id;
        var targetId = 0;
        try
        {
            await using (var setup = data.Open())
            {
                var target = new Category { Name = name, NormalizedName = name.ToLowerInvariant() };
                setup.Categories.Add(target);
                await setup.SaveChangesAsync();
                targetId = target.Id;
            }
            await using var operation = data.Open();
            var reached = false;
            var repository = new AfterProductCheck(new CategoryRepository(operation), async () =>
            {
                reached = true;
                await using var competing = data.Open();
                if (create)
                {
                    var created = await PurchaseTestData.Catalog(competing).CreateAsync(new()
                    {
                        Sku = sku, Name = "Arrival fixture", Brand = "Fixture", Color = "Black",
                        CategoryId = targetId, Price = 100000m, Stock = 1, IsActive = true,
                        SwitchType = SwitchType.Linear,
                        Connectivity = [Connectivity.Wired]
                    });
                    arrivingProductId = created.Id;
                }
                else
                {
                    var product = await competing.Products.SingleAsync(p => p.Id == data.Products[0].Id);
                    product.CategoryId = targetId;
                    await competing.SaveChangesAsync();
                }
            });
            var service = new CategoryService(repository);
            var error = await Record.ExceptionAsync(async () =>
            {
                if (rename) await service.UpdateAsync(targetId, new() { Name = name + " renamed" });
                else await service.DeleteAsync(targetId);
            });
            Assert.True(reached);
            if (rename)
                Assert.True(error is null or CategoryConcurrencyException, error?.ToString());
            else
                Assert.IsType<CategoryInUseException>(error);
            await using var verify = data.Open();
            var category = await verify.Categories.SingleAsync(c => c.Id == targetId);
            Assert.Equal(error is null ? name + " renamed" : name, category.Name);
            Assert.Equal(targetId, (await verify.Products.SingleAsync(p => p.Id == arrivingProductId)).CategoryId);
            if (create) Assert.Equal(1, await verify.Products.CountAsync(p => p.Sku == sku));
            await Assert.ThrowsAsync<CategoryRenameConfirmationRequiredException>(() =>
                new CategoryService(new CategoryRepository(verify)).UpdateAsync(targetId, new() { Name = name + " again" }));
        }
        finally
        {
            await using var cleanup = data.Open();
            await cleanup.Products.Where(p => p.Sku == sku).ExecuteDeleteAsync();
            var product = await cleanup.Products.SingleAsync(p => p.Id == data.Products[0].Id);
            product.CategoryId = data.Products[0].CategoryId;
            await cleanup.SaveChangesAsync();
            await cleanup.Categories.Where(c => c.Id == targetId).ExecuteDeleteAsync();
        }
    }

    private sealed class AfterProductCheck(ICategoryRepository inner, Func<Task> afterCheck) : ICategoryRepository
    {
        public Task<List<Category>> GetAllAsync() => inner.GetAllAsync();
        public Task<Category?> GetByIdAsync(int id) => inner.GetByIdAsync(id);
        public Task<Category?> GetByNormalizedNameAsync(string name) => inner.GetByNormalizedNameAsync(name);
        public void Add(Category category) => inner.Add(category);
        public Task<int> SaveChangeAsync() => inner.SaveChangeAsync();
        public async Task<bool> HasProductAsync(int id)
        {
            var result = await inner.HasProductAsync(id);
            Assert.False(result);
            await afterCheck();
            return result;
        }
        public Task<IDbContextTransaction> BeginTransactionAsync() => inner.BeginTransactionAsync();
        public void Remove(Category category) => inner.Remove(category);
    }
}
