

using PayOS;
using PayOS.Models.V2.PaymentRequests;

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
}