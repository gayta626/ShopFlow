using Microsoft.EntityFrameworkCore;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Repositories;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

[Collection("PostgreSQL")]
public class ChatQuotaIntegrationTests
{
    private static ShopFlowDbContext CreateDb() => new(new DbContextOptionsBuilder<ShopFlowDbContext>()
        .UseNpgsql("Host=localhost;Port=5434;Database=shopflow_test;Username=shopflow_test;Password=local_test_only").Options);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static async Task<int> CreateUserAsync()
    {
        await using var db = CreateDb();
        await db.Database.MigrateAsync();
        var email = $"quota-{Guid.NewGuid():N}@example.com";
        var user = new User { Email = email, NormalizedEmail = email.ToUpperInvariant(), FullName = "Quota Test", PasswordHash = "test-only", Role = UserRole.Customer };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static async Task CleanupAsync(int userId)
    {
        await using var db = CreateDb();
        await db.ChatQuotas.Where(q => q.UserId == userId).ExecuteDeleteAsync();
        await db.Users.Where(u => u.Id == userId).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task ConcurrentFirstRequests_AdmitExactlyFiveAndPersistAcrossContexts()
    {
        var userId = await CreateUserAsync();
        try
        {
            var clock = new Clock();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var attempts = Enumerable.Range(0, 10).Select(async _ =>
            {
                await using var db = CreateDb();
                await gate.Task;
                return await new ChatQuotaService(new ChatQuotaRepository(db), clock)
                    .TryConsumeAsync(userId, CancellationToken.None);
            }).ToArray();
            gate.SetResult();
            var results = await Task.WhenAll(attempts).WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(5, results.Count(r => r.Allowed));
            Assert.All(results.Where(r => !r.Allowed), r => Assert.Equal(60, r.RetryAfterSeconds));
            await using var verify = CreateDb();
            var quota = await verify.ChatQuotas.SingleAsync(q => q.UserId == userId);
            Assert.Equal(5, quota.MinuteCount);
            Assert.Equal(5, quota.DailyCount);
            Assert.False((await new ChatQuotaService(new ChatQuotaRepository(verify), clock)
                .TryConsumeAsync(userId, CancellationToken.None)).Allowed);
        }
        finally { await CleanupAsync(userId); }
    }

    [Fact]
    public async Task WindowAndUtcDayReset_EnforceDailyLimitAndDoNotCountRejections()
    {
        var userId = await CreateUserAsync();
        try
        {
            var clock = new Clock();
            await using var db = CreateDb();
            var service = new ChatQuotaService(new ChatQuotaRepository(db), clock);
            for (var minute = 0; minute < 6; minute++)
            {
                for (var i = 0; i < 5; i++)
                    Assert.True((await service.TryConsumeAsync(userId, CancellationToken.None)).Allowed);
                Assert.False((await service.TryConsumeAsync(userId, CancellationToken.None)).Allowed);
                clock.Now = clock.Now.AddMinutes(1);
            }
            var daily = await service.TryConsumeAsync(userId, CancellationToken.None);
            Assert.False(daily.Allowed);
            Assert.Equal("daily", daily.Limit);
            var quota = await db.ChatQuotas.AsNoTracking().SingleAsync(q => q.UserId == userId);
            Assert.Equal(30, quota.DailyCount);
            clock.Now = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
            Assert.True((await service.TryConsumeAsync(userId, CancellationToken.None)).Allowed);
            quota = await db.ChatQuotas.AsNoTracking().SingleAsync(q => q.UserId == userId);
            Assert.Equal(1, quota.DailyCount);
            Assert.Equal(1, quota.MinuteCount);
            Assert.Equal(new DateOnly(2026, 12, 1), quota.QuotaDate);
        }
        finally { await CleanupAsync(userId); }
    }
}
