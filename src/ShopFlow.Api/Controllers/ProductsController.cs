using ShopFlow.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using ShopFlow.Api.Dtos.Products;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Services;

namespace ShopFlow.Api.Controllers;

[ApiController]
[Route("api/products")]
public class ProductsController : ControllerBase
{
    private readonly ProductsService _productsService;
    private readonly ProductImageService _productImageService;
    public ProductsController(ProductsService productsService, ProductImageService productImageService)
    {
        _productsService = productsService;
        _productImageService = productImageService;
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var response = await _productsService.GetPublicById(id);
        if (response == null) return NotFound();

        return Ok(response);
    }

    [HttpGet]
    public async Task<IActionResult> GetListPublic([FromQuery] ProductQueryRequest request)
    {
        try
        {
            var response = await _productsService.GetPublicListAsync(request);
            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            return ApiProblem.Validation(HttpContext, ex.Message);
        }
    }

    [HttpGet("{productId:int}/images")]
    public async Task<IActionResult> GetProductImage(int productId)
    {
        var response = await _productImageService.GetPublicByProductIdAsync(productId);
        if (response == null) return NotFound();
        return Ok(response);
    }
}
