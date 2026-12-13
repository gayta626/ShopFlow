

using PayOS;
using PayOS.Models.V2.PaymentRequests;
using PayOS.Models.Webhooks;

namespace ShopFlow.Api.Services;

public class PayOsService
{
    private readonly PayOSClient _payOSClient;
    public PayOsService(PayOSClient payOSClient)
    {
        _payOSClient = payOSClient;
    }

    public async Task<CreatePaymentLinkResponse> CreatePaymentLinkAsync(long paymentCode, int amount, string returnUrl, string cancelUrl)
    {
        var requestLink = new CreatePaymentLinkRequest
        {
            OrderCode = paymentCode,
            Amount = amount,
            Description = "ShopFLow",
            ReturnUrl = returnUrl,
            CancelUrl = cancelUrl
        };

        return await _payOSClient.PaymentRequests.CreateAsync(requestLink);
    }
    public async Task<PaymentLink> GetPaymentLinkAsync(long paymentCode)
    {
        return await _payOSClient.PaymentRequests.GetAsync(paymentCode);
    }

    public async Task<WebhookData> VerifyWebhookAsync(string rawBody)
    {
        return await _payOSClient.Webhooks.VerifyAsync(rawBody);
    }
}