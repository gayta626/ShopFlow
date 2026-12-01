
using ShopFlow.Api.Dtos.Products;

namespace ShopFlow.Api.Dtos.Chat;

public class ChatProductResult
{
    public ProductsResponse Product { get; set; } = null!;

    public string Version { get; set; } = string.Empty;
    public DateTimeOffset DataAsOf { get; set; }
}
