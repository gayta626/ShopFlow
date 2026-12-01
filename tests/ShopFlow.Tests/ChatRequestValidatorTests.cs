using System.ComponentModel.DataAnnotations;
using ShopFlow.Api.Dtos.Chat;
using ShopFlow.Api.Services;

namespace ShopFlow.Tests;

public class ChatRequestValidatorTests
{
    [Fact]
    public void Validate_AcceptsValidHistory()
    {
        var request = new ChatMessageRequest
        {
            Message = "Có Bluetooth không?",
            History =
            [
                new() { Role = "user", Content = "Tìm bàn phím 75%." },
                new() { Role = "assistant", Content = "Bạn có ngân sách bao nhiêu?" }
            ]
        };

        ChatRequestValidator.Validate(request);
    }

    [Theory]
    [InlineData("system", "Nội dung")]
    [InlineData("tool", "Nội dung")]
    [InlineData("user", "   ")]
    public void Validate_RejectsInvalidHistoryMessage(string role, string content)
    {
        var request = new ChatMessageRequest
        {
            Message = "Tìm bàn phím.",
            History = [new() { Role = role, Content = content }]
        };

        Assert.Throws<ValidationException>(() => ChatRequestValidator.Validate(request));
    }

    [Fact]
    public void Validate_RejectsNullHistoryItem()
    {
        var request = new ChatMessageRequest
        {
            Message = "Tìm bàn phím.",
            History = [null!]
        };

        Assert.Throws<ArgumentException>(() => ChatRequestValidator.Validate(request));
    }

    [Fact]
    public void Validate_RejectsOversizedHistoryContent()
    {
        var request = new ChatMessageRequest
        {
            Message = "Tìm bàn phím.",
            History = [new() { Role = "user", Content = new string('a', 2001) }]
        };

        Assert.Throws<ValidationException>(() => ChatRequestValidator.Validate(request));
    }
}
