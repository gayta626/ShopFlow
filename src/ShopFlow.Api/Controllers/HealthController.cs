using Microsoft.AspNetCore.Mvc;
using ShopFlow.Api.Data;
using ShopFlow.Api.Infrastructure;

namespace ShopFlow.Api.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly ShopFlowDbContext _dbContext;

    public HealthController(ShopFlowDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("db")]
    public async Task<IActionResult> CheckDatabase(CancellationToken cancellationToken)
    {
        var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);

        if (!canConnect)
        {
            return ApiProblem.Result(HttpContext, 503, "SERVICE_UNAVAILABLE", "Chưa thể kết nối cơ sở dữ liệu.");
        }

        return Ok(new { status = "healthy" });
    }
}
