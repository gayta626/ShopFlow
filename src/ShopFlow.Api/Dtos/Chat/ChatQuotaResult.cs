namespace ShopFlow.Api.Dtos.Chat;

public record ChatQuotaResult(bool Allowed, int RetryAfterSeconds = 0, string? Limit = null);
