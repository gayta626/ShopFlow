using System.Globalization;
using System.Text.Json;
using ShopFlow.Api.Dtos.Chat;

namespace ShopFlow.Api.Services;

public static class ChatResponseBuilder
{
    private const string NoResultsAnswer = "Chưa tìm thấy bàn phím phù hợp với điều kiện bạn đưa ra. Bạn thử thay đổi ngân sách hoặc bộ lọc nhé.";
    public static async Task<ChatResponse> BuildAsync(string output, ChatToolEvidence evidence,
        Func<int, CancellationToken, Task<ChatProductResult?>> getCurrent,
        DateTimeOffset now, string traceId, CancellationToken cancellationToken)
    {
        var selection = Parse(output, evidence);
        var valid = selection != null;
        var ids = selection?.ProductIds ?? evidence.Products.Keys.Take(5).ToArray();
        var topics = selection?.PolicyTopics ?? evidence.Policies.Keys.ToArray();
        List<ChatProductCard> cards = [];
        List<ChatSource> sources = [];
        DateTimeOffset? earliest = null;
        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = await getCurrent(id, cancellationToken);
            // Dữ liệu đổi sau khi model đọc: bỏ thẻ để tránh tư vấn theo điều kiện cũ.
            if (current == null || current.Version != evidence.Products[id].Version)
            {
                valid = false;
                continue;
            }
            var product = current.Product;
            var url = $"/products/{product.Id}";
            cards.Add(new(product.Id, product.Sku, product.Name, product.Layout, product.Brand,
                product.SwitchType, product.Connectivity, product.Color, product.IsHotSwappable,
                product.Price, product.Stock, url));
            sources.Add(new("product", product.Id.ToString(CultureInfo.InvariantCulture), current.Version, url));
            earliest = earliest is { } prior && prior < current.DataAsOf ? prior : current.DataAsOf;
        }
        foreach (var topic in topics)
        {
            var policy = evidence.Policies[topic];
            sources.Add(new("policy", policy.Topic, policy.Version, $"/api/store-policies/{policy.Topic}"));
        }

        // Chỉ phát lời dẫn đã kiểm soát; không thể xác minh mọi khẳng định trong văn bản tự do của model.
        var answer = valid ? selection!.AnswerCode switch
        {
            "greeting" => "Chào bạn! Bạn muốn tìm bàn phím hay hỏi chính sách của ShopFlow?",
            "clarify" => "Bạn cho mình biết ngân sách, layout hoặc kiểu kết nối mong muốn nhé.",
            "out_of_scope" => "Mình chỉ hỗ trợ tra cứu bàn phím và chính sách, không thể đặt hàng, thêm giỏ hoặc hủy đơn qua chat. Để mua hàng, bạn bấm vào tên sản phẩm, chọn số lượng rồi chọn ‘Thêm vào giỏ hàng’. Bạn có thể xem và quản lý đơn trong ‘Đơn của tôi’.",
            "ordering_help" => "Bạn bấm vào tên sản phẩm để mở chi tiết, chọn số lượng rồi chọn ‘Thêm vào giỏ hàng’. Sau đó mở giỏ, chọn ‘Tiến hành đặt hàng’, kiểm tra địa chỉ và xác nhận trên website.",
            "private_data" => "Mình không hỗ trợ xem đơn hàng hoặc thông tin riêng của người khác. Bạn có thể xem đơn của mình tại ‘Đơn của tôi’.",
            "no_results" => NoResultsAnswer,
            "details" or "comparison" => string.Join("\n\n", cards.Select(card =>
                $"{card.Name}: layout {card.Layout}; switch {card.SwitchType}; " +
                $"hot swap {(card.IsHotSwappable is true ? "có" : card.IsHotSwappable is false ? "không" : "chưa có thông tin")}."))
                + "\n\nChưa có dữ liệu đã xác minh để kết luận độ ồn hoặc cảm giác gõ. Bạn xem giá và tình trạng hàng trong nguồn sản phẩm bên dưới.",
            _ => cards.Count > 0 ? "Bạn có thể tham khảo các bàn phím dưới đây. Giá và tồn kho được lấy từ catalog tại thời điểm tra cứu."
                : "Dưới đây là chính sách ShopFlow đã tra cứu."
        } : cards.Count > 0 ? "Mình đã tra cứu được các sản phẩm dưới đây. Bạn xem thông tin trên thẻ sản phẩm nhé."
            : topics.Length > 0 ? "Dưới đây là chính sách ShopFlow đã tra cứu."
            : evidence.Searched && evidence.Products.Count == 0 ? NoResultsAnswer
            : "Chưa có dữ liệu đã xác minh để trả lời. Bạn vui lòng nêu rõ bàn phím hoặc chính sách cần tìm.";

        foreach (var topic in topics)
            answer += "\n\n" + evidence.Policies[topic].Content;

        var dataAsOf = earliest ?? evidence.DataAsOf ?? now;
        if (topics.Length > 0 && evidence.DataAsOf is { } policyTime && policyTime < dataAsOf)
            dataAsOf = policyTime;
        return new(answer, cards, sources, dataAsOf, traceId);
    }

    private sealed record Selection(string AnswerCode, int[] ProductIds, string[] PolicyTopics);

    private static Selection? Parse(string output, ChatToolEvidence evidence)
    {
        try
        {
            using var document = JsonDocument.Parse(output);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var properties = root.EnumerateObject().Select(p => p.Name).ToArray();
            if (properties.Length != 3 || properties.Distinct().Count() != 3
                || properties.Any(p => p is not ("answerCode" or "productIds" or "policyTopics"))) return null;
            var code = root.GetProperty("answerCode").GetString();
            var ids = root.GetProperty("productIds").EnumerateArray().Select(p => p.GetInt32()).ToArray();
            var topics = root.GetProperty("policyTopics").EnumerateArray().Select(p => p.GetString()!).ToArray();
            if (ids.Length > 5 || topics.Length > 3 || ids.Distinct().Count() != ids.Length
                || topics.Distinct().Count() != topics.Length
                || ids.Any(id => !evidence.Products.ContainsKey(id))
                || topics.Any(topic => topic == null || !evidence.Policies.ContainsKey(topic))) return null;

            var consistent = code switch
            {
                "results" => ids.Length > 0,
                "details" => ids.Length == 1 && topics.Length == 0,
                "comparison" => ids.Length is >= 2 and <= 3 && topics.Length == 0,
                "policies" => topics.Length > 0 && ids.Length == 0,
                "no_results" => ids.Length == 0 && topics.Length == 0 && evidence.Products.Count == 0
                    && (evidence.Searched || evidence.LookedUpProduct),
                // Từ chối thao tác/hướng dẫn chung không cần bằng chứng catalog, kể cả đã tra cứu trước đó.
                "out_of_scope" or "private_data" or "ordering_help" => ids.Length == 0 && topics.Length == 0,
                "greeting" or "clarify" => ids.Length == 0 && topics.Length == 0
                    && evidence.Products.Count == 0 && evidence.Policies.Count == 0,
                _ => false
            };
            return consistent ? new Selection(code!, ids, topics) : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {
            return null;
        }
    }
}
