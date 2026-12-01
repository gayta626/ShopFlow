using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;

namespace ShopFlow.Api.Repositories;

public class ChatQuotaRepository(ShopFlowDbContext db) : IChatQuotaRepository
{
    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

    public async Task EnsureExistsAsync(int userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        RequireTransaction();
        var date = DateOnly.FromDateTime(now.UtcDateTime);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ChatQuotas" ("UserId", "MinuteWindowStartedAt", "MinuteCount", "QuotaDate", "DailyCount")
            VALUES ({userId}, {now}, 0, {date}, 0)
            ON CONFLICT ("UserId") DO NOTHING
            """, cancellationToken);
    }

    public async Task<ChatQuota> GetForUpdateAsync(int userId, CancellationToken cancellationToken)
    {
        RequireTransaction();
        // Không dùng entity đã tracking từ lần trước: cần bộ đếm mới nhất sau khi lấy khóa.
        var rows = await db.ChatQuotas.FromSqlInterpolated($"""
            SELECT * FROM "ChatQuotas" WHERE "UserId" = {userId} FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        return rows.Single();
    }

    public async Task SaveAsync(ChatQuota quota, CancellationToken cancellationToken)
    {
        RequireTransaction();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ChatQuotas"
            SET "MinuteWindowStartedAt" = {quota.MinuteWindowStartedAt}, "MinuteCount" = {quota.MinuteCount},
                "QuotaDate" = {quota.QuotaDate}, "DailyCount" = {quota.DailyCount}
            WHERE "UserId" = {quota.UserId}
            """, cancellationToken);
    }

    private void RequireTransaction()
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Quota phải được xử lý trong transaction.");
    }
}
