using ShopFlow.Api.Dtos.Chat;

namespace ShopFlow.Api.Services;

public sealed class ChatToolEvidence
{
    public Dictionary<int, ChatProductResult> Products { get; } = [];
    public Dictionary<string, StorePolicyResponse> Policies { get; } = [];
    public bool Searched { get; private set; }
    public bool LookedUpProduct { get; private set; }
    public DateTimeOffset? DataAsOf { get; private set; }

    public void Capture(string toolName, object? result, DateTimeOffset queriedAt)
    {
        if (toolName == "SearchKeyboards" && result is List<ChatProductResult> products)
        {
            Searched = true;
            Products.Clear();
            foreach (var product in products) Products[product.Product.Id] = product;
        }
        else if (toolName == "GetKeyboardDetails")
        {
            LookedUpProduct = true;
            if (result is ChatProductResult product) Products[product.Product.Id] = product;
        }
        else if (toolName == "GetStorePolicy" && result is StorePolicyResponse policy)
        {
            Policies[policy.Topic] = policy;
        }
        DataAsOf = DataAsOf is { } previous && previous < queriedAt ? previous : queriedAt;
    }
}
