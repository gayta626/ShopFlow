using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopFlow.Api.Services;

namespace ShopFlow.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/store-policies")]
public class StorePoliciesController : ControllerBase
{
    private readonly StorePolicyService _storePolicyService;

    public StorePoliciesController(StorePolicyService storePolicyService)
    {
        _storePolicyService = storePolicyService;
    }

    [HttpGet("{topic}")]
    public async Task<IActionResult> GetByTopicAsync(string topic, CancellationToken cancellationToken)
    {
        var policy = await _storePolicyService.GetByTopicAsync(topic, cancellationToken);
        if (policy == null) return NotFound();

        return Ok(policy);
    }
}
