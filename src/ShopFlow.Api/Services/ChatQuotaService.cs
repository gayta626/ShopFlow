using ShopFlow.Api.Dtos.Chat;
using ShopFlow.Api.Repositories;

namespace ShopFlow.Api.Services;

public class ChatQuotaService(IChatQuotaRepository repository, TimeProvider timeProvider)
{
    public async Task<ChatQuotaResult> TryConsumeAsync(int userId, CancellationToken cancellationToken)
    {
        if (userId <= 0) throw new ArgumentException("UserId phải lớn hơn 0.", nameof(userId));

        await using var transaction = await repository.BeginTransactionAsync(cancellationToken);
        await repository.EnsureExistsAsync(userId, timeProvider.GetUtcNow(), cancellationToken);
        var quota = await repository.GetForUpdateAsync(userId, cancellationToken);
        // Lấy giờ sau khi chờ khóa để không tính theo cửa sổ đã hết hạn trong lúc chờ.
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (quota.QuotaDate != today)
        {
            quota.QuotaDate = today;
            quota.DailyCount = 0;
        }
        if (now >= quota.MinuteWindowStartedAt.AddMinutes(1))
        {
            quota.MinuteWindowStartedAt = now;
            quota.MinuteCount = 0;
        }

        if (quota.DailyCount >= 30 || quota.MinuteCount >= 5)
        {
            var dailyLimited = quota.DailyCount >= 30;
            var nextAllowed = dailyLimited
                ? new DateTimeOffset(today.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                : quota.MinuteWindowStartedAt.AddMinutes(1);
            if (quota.MinuteCount >= 5 && quota.MinuteWindowStartedAt.AddMinutes(1) > nextAllowed)
                nextAllowed = quota.MinuteWindowStartedAt.AddMinutes(1);
            return new ChatQuotaResult(false,
                Math.Max(1, (int)Math.Ceiling((nextAllowed - now).TotalSeconds)),
                dailyLimited ? "daily" : "minute");
        }

        quota.MinuteCount++;
        quota.DailyCount++;
        await repository.SaveAsync(quota, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ChatQuotaResult(true);
    }
}
