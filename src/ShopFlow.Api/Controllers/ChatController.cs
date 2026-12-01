using System.ComponentModel.DataAnnotations;
using Google.GenAI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopFlow.Api.Dtos.Chat;
using ShopFlow.Api.Services;

namespace ShopFlow.Api.Controllers;

[ApiController]
[Route("api/chat")]
[Authorize(Roles = "Customer")]
public class ChatController : ControllerBase
{
    private readonly GeminiService _geminiService;
    private readonly IWebHostEnvironment _environment;
    private readonly ChatQuotaService _quotaService;

    public ChatController(GeminiService geminiService, IWebHostEnvironment environment, ChatQuotaService quotaService)
    {
        _geminiService = geminiService;
        _environment = environment;
        _quotaService = quotaService;
    }

    [HttpPost]
    public async Task<IActionResult> GenerateAsync(ChatMessageRequest request, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirst("sub")?.Value, out var userId) || userId <= 0)
            return Unauthorized();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));

        try
        {
            ChatRequestValidator.Validate(request);

            var quota = await _quotaService.TryConsumeAsync(userId, timeout.Token);
            if (!quota.Allowed)
            {
                Response.Headers["Retry-After"] = quota.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return StatusCode(429, new
                {
                    code = "CHAT_QUOTA_EXCEEDED",
                    message = quota.Limit == "daily" ? "Đã hết 30 lượt chat trong ngày UTC." : "Tối đa 5 lượt chat trong một phút.",
                    retryAfterSeconds = quota.RetryAfterSeconds
                });
            }

            var response = await _geminiService.GenerateReplyAsync(request,
                System.Diagnostics.Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier, timeout.Token);
            return Ok(response);
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (ArgumentException)
        {
            return BadRequest(new { message = "Dữ liệu chat không hợp lệ." });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(504, new { message = "Gemini phản hồi quá thời gian cho phép." });
        }
        catch (ApiException)
        {
            return StatusCode(503, new { message = "Gemini chưa khả dụng. Kiểm tra key, model và quota." });
        }
        catch (Npgsql.NpgsqlException)
        {
            return StatusCode(503, new { message = "Chưa thể kiểm tra hạn mức chat. Vui lòng thử lại sau." });
        }
        catch (HttpRequestException)
        {
            return StatusCode(503, new { message = "Không kết nối được Gemini." });
        }
        catch (InvalidOperationException)
        {
            return StatusCode(503, new { message = "Gemini chưa được cấu hình hoặc không trả về văn bản." });
        }
    }

    [HttpPost("test")]
    public Task<IActionResult> TestAsync(ChatMessageRequest request, CancellationToken cancellationToken) =>
        _environment.IsDevelopment() ? GenerateAsync(request, cancellationToken)
            : Task.FromResult<IActionResult>(NotFound());
}
