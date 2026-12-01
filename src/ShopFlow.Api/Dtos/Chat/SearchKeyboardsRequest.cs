

using ShopFlow.Api.Entities;

namespace ShopFlow.Api.Dtos.Chat;

public class SearchKeyboardsRequest
{
    public string? Query { get; set; } = string.Empty;
    public string? Layout { get; set; }

    public int? CategoryId { get; set; }

    public decimal? MinPrice { get; set; }

    public decimal? MaxPrice { get; set; }

    public SwitchType? SwitchType { get; set; }

    public Connectivity? Connectivity { get; set; }
}
