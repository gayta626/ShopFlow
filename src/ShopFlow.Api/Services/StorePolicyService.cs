

using System.Text.Json;
using ShopFlow.Api.Dtos.Chat;

namespace ShopFlow.Api.Services;

public class StorePolicyService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IWebHostEnvironment _environment;

    public StorePolicyService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }
    public async Task<StorePolicyResponse?> GetByTopicAsync(string topic, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(topic)) return null;

        string query = topic.Trim().ToLowerInvariant();
        if (query is not ("shipping" or "cancellation" or "payment"))
        {
            return null;
        }
        var filePath = Path.Combine(_environment.ContentRootPath, "Content", "store-policies.json");
        var json = await File.ReadAllTextAsync(filePath, cancellationToken);
        var policies = JsonSerializer.Deserialize<List<StorePolicyResponse>>(json, JsonOptions)
            ?? throw new InvalidDataException("Danh sách chính sách không hợp lệ.");

        // Topic hợp lệ mà thiếu nội dung là lỗi cấu hình, không phải không tìm thấy chủ đề.
        var policy = policies.SingleOrDefault(policy => policy != null && policy.Topic == query);
        if (policy == null || string.IsNullOrWhiteSpace(policy.Version) ||
            string.IsNullOrWhiteSpace(policy.Content))
        {
            throw new InvalidDataException("Thiếu nội dung hoặc phiên bản chính sách.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return policy;
    }
}
