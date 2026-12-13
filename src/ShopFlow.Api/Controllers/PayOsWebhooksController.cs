
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PayOS.Exceptions;
using ShopFlow.Api.Exceptions;
using ShopFlow.Api.Infrastructure;
using ShopFlow.Api.Services;

namespace ShopFlow.Api.Controllers;

[ApiController]
[Route("api/webhooks/payos")]
[AllowAnonymous]
public class PayOsWebhooksController : ControllerBase
{
    private readonly PaymentService _paymentService;

    public PayOsWebhooksController(PaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpPost]
    public async Task<IActionResult> ReceiveAsync()
    {
        try
        {
            using var reader = new StreamReader(Request.Body, leaveOpen: true);
            var rawBody = await reader.ReadToEndAsync();

            await _paymentService.HandleWebhookAsync(rawBody);
            return Ok();
        }
        catch (Exception ex) when (ex is WebhookException or InvalidSignatureException)
        {
            return ApiProblem.Result(HttpContext, 400, "INVALID_WEBHOOK", "Webhook không hợp lệ.");
        }
        catch (OrderRuleException ex) when (ex.Code == "PAYMENT_NOT_FOUND")
        {
            return ApiProblem.Result(HttpContext, 404, ex.Code, "Không tìm thấy lần thanh toán.");
        }
        catch (OrderRuleException ex) when (ex.Code is "PAYMENT_DATA_MISMATCH" or "PAYMENT_RECONCILIATION_REQUIRED")
        {
            return ApiProblem.Result(HttpContext, 409, ex.Code, ex.Message);
        }
    }
}
