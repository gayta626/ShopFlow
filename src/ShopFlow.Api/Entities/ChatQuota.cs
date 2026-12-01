namespace ShopFlow.Api.Entities;

public class ChatQuota
{
    public int UserId { get; set; }

    public DateTimeOffset MinuteWindowStartedAt { get; set; }

    public int MinuteCount { get; set; }

    public DateOnly QuotaDate { get; set; }

    public int DailyCount { get; set; }

    public User User { get; set; } = null!;
}
