

using System.ComponentModel.DataAnnotations;

namespace ShopFlow.Api.Dtos.Chat;

public class ChatHistoryMessage
{
    [Required]
    [RegularExpression("^(user|assistant)$", ErrorMessage = "Role chi duoc la user hoac assistant")]
    public string Role { get; set; } = string.Empty;
    [Required]
    [MaxLength(2000)]
    public string Content { get; set; } = string.Empty;


}