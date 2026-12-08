

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopFlow.Api.Services;

namespace ShopFlow.Api.Controllers;

[ApiController]
[Route("api/orders/{orderId:int}/payment")]
[Authorize(Roles = "Customer")]
public class PaymentsController : ControllerBase
{
    private readonly PaymentService _paymentService;

    public PaymentsController(PaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpGet]
    public async Task<IActionResult> GetForOrder(int orderId)
    {
        var sub = User.FindFirst("sub")?.Value;
        if (!int.TryParse(sub, out var userId) || userId <= 0)
        {
            return Unauthorized();
        }

        var response = await _paymentService.GetForOrderAsync(orderId, userId);
        if (response == null) return NotFound();

        return Ok(response);
    }
}
