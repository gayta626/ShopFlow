

namespace ShopFlow.Api.Dtos.Payments;

public class PaymentResponse
{
    public int OrderId { get; set; }

    public long PaymentCode { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string? CheckoutUrl { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? PaidAt { get; set; }


}
