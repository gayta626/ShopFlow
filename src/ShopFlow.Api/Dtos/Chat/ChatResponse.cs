using ShopFlow.Api.Entities;

namespace ShopFlow.Api.Dtos.Chat;

public record ChatResponse(string Answer, IReadOnlyList<ChatProductCard> Products,
    IReadOnlyList<ChatSource> Sources, DateTimeOffset DataAsOf, string TraceId)
{
    public SearchKeyboardsRequest? SearchContext { get; init; }
}

public record ChatSource(string Kind, string Id, string Version, string Url);

public record ChatProductCard(int Id, string Sku, string Name, string Layout, string Brand,
    SwitchType SwitchType, IReadOnlyList<Connectivity> Connectivity, string Color,
    bool? IsHotSwappable, decimal Price, long Stock, string Url);
