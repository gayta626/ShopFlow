

using Microsoft.EntityFrameworkCore;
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
        await using var transaction = await _paymentRepository.BeginTransactionAsync();
        var order = await _paymentRepository.GetOrderForPaymentUpdateAsync(orderId, userId);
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
                    await transaction.CommitAsync();
                    var link = await GetMatchingLinkAsync(latestPayment);
                    if (latestPayment.Amount != order.TotalAmount || link.Status != PaymentLinkStatus.Pending ||
                        link.AmountPaid != 0 || link.AmountRemaining != link.Amount ||
                        latestPayment.ExpiresAt <= DateTimeOffset.UtcNow || !Guid.TryParseExact(link.Id, "N", out _))
                        throw new OrderRuleException("PAYMENT_RECONCILIATION_REQUIRED", "Cần đối soát link thanh toán.");

                    return await SavePendingLinkAsync(latestPayment, link.Id, $"https://pay.payos.vn/web/{link.Id}");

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
        await transaction.CommitAsync();
        var paymentLink = await _payOsService.CreatePaymentLinkAsync(payment.PaymentCode, (int)payment.Amount, returnUrl, cancelUrl);
        return await SavePendingLinkAsync(payment, paymentLink.PaymentLinkId, paymentLink.CheckoutUrl);
    }

    private async Task<PaymentResponse> SavePendingLinkAsync(Payment payment, string linkId, string checkoutUrl)
    {
        payment.PaymentLinkId = linkId;
        payment.CheckoutUrl = checkoutUrl;
        payment.Status = PaymentStatus.Pending;
        try
        {
            await _paymentRepository.SaveChangeAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Một request khác có thể vừa lưu cùng link hoặc webhook đã ghi nhận tiền.
            var stored = await _paymentRepository.GetByPaymentCodeNoTrackingAsync(payment.PaymentCode);
            if (stored?.Status != PaymentStatus.Pending || stored.Order.Status != OrderStatus.Pending ||
                stored.PaymentLinkId != linkId || stored.Amount != payment.Amount ||
                string.IsNullOrWhiteSpace(stored.CheckoutUrl) || stored.ExpiresAt <= DateTimeOffset.UtcNow)
                throw new OrderRuleException("PAYMENT_RECONCILIATION_REQUIRED", "Trạng thái thanh toán đã thay đổi.");
            payment = stored;
        }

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

        return (await GetMatchingLinkAsync(payment)).Status.ToString();
    }

    private async Task<PaymentLink> GetMatchingLinkAsync(Payment payment)
    {
        var result = await _payOsService.GetPaymentLinkAsync(payment.PaymentCode);
        if (result.OrderCode != payment.PaymentCode ||
            result.Amount != payment.Amount ||
            (payment.PaymentLinkId != null &&
             !string.Equals(result.Id, payment.PaymentLinkId, StringComparison.Ordinal)))
        {
            throw new OrderRuleException(
                "PAYMENT_DATA_MISMATCH", "Thông tin thanh toán không khớp.");
        }

        return result;
    }

    public async Task HandleWebhookAsync(string rawBody)
    {
        var data = await _payOsService.VerifyWebhookAsync(rawBody);
        var payment = await _paymentRepository.GetByPaymentCodeAsync(data.OrderCode);
        if (payment == null) throw new OrderRuleException("PAYMENT_NOT_FOUND", $"Khong tim thay lan thanh toan {data.OrderCode}");

        if (data.Amount != payment.Amount || data.Currency != payment.Currency || (payment.PaymentLinkId != null && payment.PaymentLinkId != data.PaymentLinkId))
        {
            throw new OrderRuleException("PAYMENT_DATA_MISMATCH", "Thong tin thanh toan chua trung khop");

        }
        if (data.Code != "00") return;

        if (payment.Status == PaymentStatus.Paid &&
    (payment.Order.Status is OrderStatus.Paid or OrderStatus.Shipped or OrderStatus.Completed))
        {
            return;
        }

        if (payment.Status != PaymentStatus.Pending || payment.Order.Status is not OrderStatus.Pending)
        {
            throw new OrderRuleException("PAYMENT_RECONCILIATION_REQUIRED", "Don hang dang khong trong trang thai hop le");

        }

        var paidAt = DateTimeOffset.UtcNow;
        payment.PaidAt = paidAt;
        payment.Order.PaidAt = paidAt;
        payment.Status = PaymentStatus.Paid;
        payment.Order.Status = OrderStatus.Paid;
        try
        {
            await _paymentRepository.SaveChangeAsync();
            return;
        }
        catch (DbUpdateConcurrencyException)
        {
            var latestPayment = await _paymentRepository.GetByPaymentCodeNoTrackingAsync(data.OrderCode);
            if (latestPayment != null &&
                latestPayment.Amount == data.Amount &&
                latestPayment.Currency == data.Currency &&
                (latestPayment.PaymentLinkId == null || latestPayment.PaymentLinkId == data.PaymentLinkId) &&
                latestPayment.Status == PaymentStatus.Paid &&
                latestPayment.Order.Status is OrderStatus.Paid or OrderStatus.Shipped or OrderStatus.Completed)
            {
                return;
            }

            throw new OrderRuleException("PAYMENT_RECONCILIATION_REQUIRED",
                "Cần đối soát thanh toán sau khi dữ liệu thay đổi đồng thời.");
        }
    }
}
