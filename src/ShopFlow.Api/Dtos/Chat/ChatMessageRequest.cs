

using System.ComponentModel.DataAnnotations;

namespace ShopFlow.Api.Dtos.Chat;

public class ChatMessageRequest
{
    [Required]
    [MaxLength(2000)]
    public string Message { get; set; } = string.Empty;

    [Required]
    [MaxLength(6)]
    public List<ChatHistoryMessage> History { get; set; } = new();

    public SearchKeyboardsRequest? SearchContext { get; set; }
}
