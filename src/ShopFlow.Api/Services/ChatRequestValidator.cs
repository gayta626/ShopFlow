

using System.ComponentModel.DataAnnotations;
using ShopFlow.Api.Dtos.Chat;

namespace ShopFlow.Api.Services;

public class ChatRequestValidator
{
    public static void Validate(ChatMessageRequest request)
    {
        if (request == null) throw new ArgumentException();

        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        if (request.SearchContext != null) ChatSearchSession.Validate(request.SearchContext);

        foreach (var message in request.History)
        {
            if (message == null)
                throw new ArgumentException("Lịch sử không được chứa tin nhắn null.", nameof(request));

            Validator.ValidateObject(message, new ValidationContext(message), validateAllProperties: true);
        }
    }
}
