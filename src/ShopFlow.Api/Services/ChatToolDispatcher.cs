

using System.Text.Json;
using ShopFlow.Api.Dtos.Chat;

namespace ShopFlow.Api.Services;

public class ChatToolDispatcher
{
    private readonly ProductsService _productService;
    private readonly StorePolicyService _storePolicyService;

    public ChatToolDispatcher(ProductsService productsService, StorePolicyService storePolicyService)
    {
        _productService = productsService;
        _storePolicyService = storePolicyService;
    }

    public async Task<object?> ExecuteAsync(string toolName, JsonElement arguments, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (arguments.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Tham số tool phải là JSON object.");
        switch (toolName)
        {
            case "SearchKeyboards":
                RequireFields(arguments, "query", "layout", "categoryId", "minPrice", "maxPrice", "switchType", "connectivity");
                SearchKeyboardsRequest request;
                try
                {
                    request = arguments.Deserialize<SearchKeyboardsRequest>(new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    }) ?? throw new ArgumentException("Tham số tìm kiếm không hợp lệ.");
                }
                catch (JsonException ex)
                {
                    throw new ArgumentException("Tham số tìm kiếm sai kiểu dữ liệu.", nameof(arguments), ex);
                }
                return await _productService.SearchForChatAsync(request, cancellationToken);

            case "GetKeyboardDetails":
                RequireFields(arguments, "productId");
                if (!arguments.TryGetProperty("productId", out var idElement)
                    || idElement.ValueKind != JsonValueKind.Number
                    || !idElement.TryGetInt32(out var productId)
                    || productId <= 0)
                {
                    throw new ArgumentException("productId phải là số nguyên dương.");
                }
                return await _productService.GetDetailsForChatAsync(productId, cancellationToken);

            case "GetStorePolicy":
                RequireFields(arguments, "topic");
                if (!arguments.TryGetProperty("topic", out var topicElement)
                    || topicElement.ValueKind != JsonValueKind.String)
                {
                    throw new ArgumentException("topic phải là chuỗi.");
                }

                var topic = topicElement.GetString()?.Trim().ToLowerInvariant();
                if (topic is not ("shipping" or "cancellation" or "payment"))
                    throw new ArgumentException("topic chỉ chấp nhận shipping, cancellation hoặc payment.");

                return await _storePolicyService.GetByTopicAsync(topic, cancellationToken);

            default:
                throw new ArgumentException("Tool không được phép.", nameof(toolName));
        }
    }

    private static void RequireFields(JsonElement arguments, params string[] allowed)
    {
        var names = arguments.EnumerateObject().Select(p => p.Name).ToArray();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length
            || names.Any(name => !allowed.Contains(name, StringComparer.OrdinalIgnoreCase)))
            throw new ArgumentException("Tham số không thuộc schema tool.");
    }
}
