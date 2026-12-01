using System.Text.Json;
using ShopFlow.Api.Dtos.Chat;
using ShopFlow.Api.Entities;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ShopFlow.Api.Services;

// Chỉ giữ điều kiện tìm catalog công khai, không giữ bằng chứng sản phẩm hoặc quyền của khách.
public sealed class ChatSearchSession
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public SearchKeyboardsRequest? Current { get; private set; }

    public ChatSearchSession(SearchKeyboardsRequest? previous)
    {
        if (previous != null) Validate(previous);
        Current = previous;
    }

    public SearchKeyboardsRequest Resolve(JsonElement arguments, string? message = null)
    {
        try { return ResolveCore(arguments, message); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        { throw new ArgumentException("Tham số tìm kiếm sai định dạng.", ex); }
    }

    private SearchKeyboardsRequest ResolveCore(JsonElement arguments, string? message)
    {
        if (arguments.ValueKind != JsonValueKind.Object) throw new ArgumentException("Bộ lọc phải là object.");
        var allowed = new[] { "query", "layout", "categoryId", "minPrice", "maxPrice", "switchType", "connectivity", "resetFilters" };
        if (arguments.EnumerateObject().Any(p => !allowed.Contains(p.Name)))
            throw new ArgumentException("Bộ lọc chứa trường không được hỗ trợ.");
        var reset = arguments.TryGetProperty("resetFilters", out var flag) && flag.GetBoolean();
        // Model có thể đánh dấu reset sai ở câu thu hẹp: ý định rõ của khách ưu tiên hơn cờ model.
        if (Current != null && IsRefinement(message)) reset = false;
        var previous = reset ? null : Current;
        var next = arguments.Deserialize<SearchKeyboardsRequest>(JsonOptions) ?? new();
        next.Query = NormalizeQuery(next.Query) ?? previous?.Query;
        next.Layout = string.IsNullOrWhiteSpace(next.Layout) ? previous?.Layout : next.Layout.Trim();
        next.CategoryId ??= previous?.CategoryId;
        next.MinPrice ??= previous?.MinPrice;
        next.MaxPrice ??= previous?.MaxPrice;
        next.SwitchType ??= previous?.SwitchType;
        next.Connectivity ??= previous?.Connectivity;
        Validate(next);
        return next;
    }

    public void Accept(SearchKeyboardsRequest filters) => Current = filters;

    public static void Validate(SearchKeyboardsRequest filters)
    {
        if (filters.Query?.Length > 100 || filters.Layout?.Length > 100 || filters.CategoryId <= 0 || filters.MinPrice < 0
            || filters.MaxPrice < 0 || filters.MinPrice > filters.MaxPrice
            || (filters.SwitchType.HasValue && !Enum.IsDefined(filters.SwitchType.Value))
            || (filters.Connectivity.HasValue && ((int)filters.Connectivity.Value < 1 || (int)filters.Connectivity.Value > 7)))
            throw new ArgumentException("Bộ lọc chat không hợp lệ.");
    }

    private static string? NormalizeQuery(string? query)
    {
        var value = query?.Trim();
        return string.IsNullOrEmpty(value) || value.ToLowerInvariant() is "bàn phím" or "ban phim" or "keyboard" or "keyboards"
            ? null : value;
    }

    private static bool IsRefinement(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;
        var normalized = string.Concat(message.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant().Replace('đ','d');
        if (Regex.IsMatch(normalized, @"\b(bo (het |tat ca )?(bo loc|dieu kien)|tim moi|tim lai tu dau)\b")) return false;
        return Regex.IsMatch(normalized, @"\b(trong so (do|nay)|chi (lay|can|chon|giu)|vua (goi y|tim)|nhung mau (do|nay)|mau nao co)\b");
    }
}
