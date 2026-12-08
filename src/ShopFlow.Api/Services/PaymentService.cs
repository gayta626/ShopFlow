

using PayOS.Models.V2.PaymentRequests;
using ShopFlow.Api.Dtos.Payments;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Exceptions;
using ShopFlow.Api.Repositories;

namespace ShopFlow.Api.Services;

public class PaymentService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly PayOsService _payOsService;

    public PaymentService(IPaymentRepository paymentRepository, PayOsService payOsService)
    {
        _paymentRepository = paymentRepository;
        _payOsService = payOsService;
    }

    public async Task<PaymentResponse?> GetForOrderAsync(int orderId, int userId)
    {
        var order = await _paymentRepository.GetOrderForUserAsync(orderId, userId);
        if (order == null) return null;
        var latestPayment = await _paymentRepository.GetLatestForOrderAsync(orderId);
        if (latestPayment == null) return null;

        return new PaymentResponse
        {
            OrderId = orderId,
            PaymentCode = latestPayment.PaymentCode,
            Amount = latestPayment.Amount,
            Currency = latestPayment.Currency,
            Status = latestPayment.Status.ToString(),
            CheckoutUrl = latestPayment.CheckoutUrl,
            ExpiresAt = latestPayment.ExpiresAt,
            PaidAt = latestPayment.PaidAt
        };
    }

    public async Task<PaymentResponse?> CreateForOrderAsync(int orderId, int userId, string returnUrl, string cancelUrl)
    {
        var order = await _paymentRepository.GetOrderForUserAsync(orderId, userId);
        if (order == null) return null;
        if (order.Status != OrderStatus.Pending)
            throw new OrderRuleException("INVALID_ORDER_STATUS", "Chỉ được thanh toán đơn đang chờ xử lý.");
        if (order.TotalAmount <= 0 || order.TotalAmount > int.MaxValue ||
            order.TotalAmount != decimal.Truncate(order.TotalAmount))
            throw new ArgumentException("Tổng tiền phải là số nguyên VND dương và không vượt quá giới hạn hỗ trợ.");

        var latestPayment = await _paymentRepository.GetLatestForOrderAsync(orderId);
        if (latestPayment != null)
        {
            switch (latestPayment.Status)
            {
                case PaymentStatus.Creating:
                    throw new OrderRuleException(
                        "PAYMENT_PROCESSING", "Thanh toán đang được xử lý. Vui lòng thử lại sau.");

                case PaymentStatus.Pending:
                    // Chưa xác minh với payOS thì không tạo lần mới chỉ vì link đã hết hạn ở local.
                    if (string.IsNullOrWhiteSpace(latestPayment.CheckoutUrl) ||
                        (latestPayment.ExpiresAt.HasValue && latestPayment.ExpiresAt.Value <= DateTimeOffset.UtcNow))
                    {
                        throw new OrderRuleException(
                            "PAYMENT_RECONCILIATION_REQUIRED", "Cần kiểm tra lại trạng thái thanh toán với payOS.");
                    }

                    return new PaymentResponse
                    {
                        OrderId = latestPayment.OrderId,
                        PaymentCode = latestPayment.PaymentCode,
                        Amount = latestPayment.Amount,
                        Currency = latestPayment.Currency,
                        Status = latestPayment.Status.ToString(),
                        CheckoutUrl = latestPayment.CheckoutUrl,
                        ExpiresAt = latestPayment.ExpiresAt,
                        PaidAt = latestPayment.PaidAt
                    };

                case PaymentStatus.Paid:
                    throw new OrderRuleException(
                        "PAYMENT_ALREADY_PAID", "Đơn hàng đã có lần thanh toán thành công.");

                case PaymentStatus.Failed:
                case PaymentStatus.Cancelled:
                case PaymentStatus.Expired:
                    break;

                default:
                    throw new OrderRuleException(
                        "INVALID_PAYMENT_STATUS", "Trạng thái thanh toán không hợp lệ.");
            }
        }
        var payment = new Payment
        {
            OrderId = orderId,
            Amount = order.TotalAmount,
            Currency = "VND",
            Status = PaymentStatus.Creating,
            PaymentCode = Random.Shared.NextInt64(1, 9_000_000_000_000_000)
        };

        _paymentRepository.Add(payment);
        await _paymentRepository.SaveChangeAsync();
        var paymentLink = await _payOsService.CreatePaymentLinkAsync(payment.PaymentCode, (int)payment.Amount, returnUrl, cancelUrl);
        payment.PaymentLinkId = paymentLink.PaymentLinkId;
        payment.CheckoutUrl = paymentLink.CheckoutUrl;
        payment.Status = PaymentStatus.Pending;
        await _paymentRepository.SaveChangeAsync();

        return new PaymentResponse
        {
            OrderId = payment.OrderId,
            PaymentCode = payment.PaymentCode,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Status = payment.Status.ToString(),
            CheckoutUrl = payment.CheckoutUrl,
            ExpiresAt = payment.ExpiresAt,
            PaidAt = payment.PaidAt
        };
    }

    public async Task<string?> GetProviderStatusForOrderAsync(int orderId, int userId)
    {
        var order = await _paymentRepository.GetOrderForUserAsync(orderId, userId);
        if (order == null) return null;

        var payment = await _paymentRepository.GetLatestForOrderAsync(orderId);
        if (payment == null) return null;

        var result = await _payOsService.GetPaymentLinkAsync(payment.PaymentCode);
        if (result.OrderCode != payment.PaymentCode ||
            result.Amount != payment.Amount ||
            (payment.PaymentLinkId != null &&
             !string.Equals(result.Id, payment.PaymentLinkId, StringComparison.Ordinal)))
        {
            throw new OrderRuleException(
                "PAYMENT_DATA_MISMATCH", "Thông tin thanh toán không khớp.");
        }

        return result.Status.ToString();
    }
}
