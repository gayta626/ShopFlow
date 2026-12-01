using System.Text.Json;
using Google.GenAI.Types;
using ShopFlow.Api.Dtos.Chat;

namespace ShopFlow.Api.Services;

public static class GeminiToolLoop
{
    public static async Task<string> RunAsync(
        string message,
        Func<List<Content>, CancellationToken, Task<GenerateContentResponse>> generate,
        Func<string, JsonElement, CancellationToken, Task<object?>> execute,
        CancellationToken cancellationToken,
        IReadOnlyList<ChatHistoryMessage>? history = null)
    {
        ChatRequestValidator.Validate(new ChatMessageRequest { Message = message, History = history?.ToList() ?? [] });
        List<Content> contents = history?.Select(item => new Content
        {
            Role = item.Role == "assistant" ? "model" : "user",
            Parts = [new Part { Text = item.Content }]
        }).ToList() ?? [];
        contents.Add(new() { Role = "user", Parts = [new() { Text = message }] });
        var toolCount = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = await generate(contents, cancellationToken);
            var content = response.Candidates?.FirstOrDefault()?.Content;
            var parts = content?.Parts;
            if (parts == null || parts.Count == 0)
                throw new InvalidOperationException("Gemini không trả về nội dung.");

            var calls = parts.Where(part => part.FunctionCall != null)
                .Select(part => part.FunctionCall!).ToList();
            if (calls.Count == 0)
            {
                var reply = string.Concat(parts.Where(part => part.Thought != true)
                    .Select(part => part.Text)).Trim();
                if (reply.Length == 0)
                    throw new InvalidOperationException("Gemini không trả về văn bản.");
                return reply;
            }

            // Tính từng tool, kể cả khi Gemini đề nghị nhiều tool trong một lượt.
            if (calls.Count > 3 - toolCount)
                return "Đã đạt giới hạn tra cứu cho câu hỏi này. Bạn vui lòng hỏi cụ thể hơn.";

            // Giữ nguyên parts và thought signature của model cho lượt gọi tiếp theo.
            contents.Add(content!);
            List<Part> results = [];
            foreach (var call in calls)
            {
                cancellationToken.ThrowIfCancellationRequested();
                toolCount++;
                Dictionary<string, object> payload;
                try
                {
                    var result = await execute(call.Name ?? string.Empty,
                        JsonSerializer.SerializeToElement(call.Args), cancellationToken);
                    payload = new() { ["output"] = JsonSerializer.SerializeToElement(result) };
                }
                catch (ArgumentException)
                {
                    payload = new() { ["error"] = "Tool hoặc tham số không hợp lệ. Chỉ dùng đúng schema đã khai báo." };
                }
                results.Add(new Part
                {
                    FunctionResponse = new FunctionResponse
                    {
                        Id = call.Id, Name = call.Name, Response = payload
                    }
                });
            }
            contents.Add(new Content { Role = "user", Parts = results });
        }
    }
}
