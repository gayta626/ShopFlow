using System.ComponentModel.DataAnnotations;
using Google.GenAI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopFlow.Api.Dtos.Chat;
using ShopFlow.Api.Services;
using ShopFlow.Api.Infrastructure;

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
                var problem = ApiProblem.Create(
                    HttpContext,
                    status: 429,
                    code: "CHAT_QUOTA_EXCEEDED",
                    title: "Đã vượt hạn mức chat",
                    detail: quota.Limit == "daily" ? "Đã hết 30 lượt chat trong ngày UTC." : "Tối đa 5 lượt chat trong một phút."
                );

                problem.Extensions["retryAfterSeconds"] = quota.RetryAfterSeconds;
                return ApiProblem.ToResult(problem);
            }

            var response = await _geminiService.GenerateReplyAsync(request,
                System.Diagnostics.Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier, timeout.Token);
            return Ok(response);
        }
        catch (ValidationException ex)
        {
            return ApiProblem.Validation(HttpContext, ex.Message,
                ex.ValidationResult?.MemberNames.FirstOrDefault() ?? "");
        }
        catch (ArgumentException)
        {
            return ApiProblem.Validation(HttpContext, "Dữ liệu chat không hợp lệ.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApiProblem.Result(HttpContext, 504, "AI_TIMEOUT", "Gemini phản hồi quá thời gian cho phép.");
        }
        catch (ApiException)
        {
            return ApiProblem.Result(HttpContext, 503, "AI_UNAVAILABLE", "Trợ lý hiện chưa khả dụng. Vui lòng thử lại sau.");
        }
        catch (Npgsql.NpgsqlException)
        {
            return ApiProblem.Result(HttpContext, 503, "SERVICE_UNAVAILABLE", "Chưa thể kiểm tra hạn mức chat. Vui lòng thử lại sau.");
        }
        catch (HttpRequestException)
        {
            return ApiProblem.Result(HttpContext, 503, "AI_UNAVAILABLE", "Trợ lý hiện chưa khả dụng. Vui lòng thử lại sau.");
        }
        catch (InvalidOperationException)
        {
            return ApiProblem.Result(HttpContext, 503, "AI_UNAVAILABLE", "Trợ lý hiện chưa khả dụng. Vui lòng thử lại sau.");
        }
    }

    [HttpPost("test")]
    public Task<IActionResult> TestAsync(ChatMessageRequest request, CancellationToken cancellationToken) =>
        _environment.IsDevelopment() ? GenerateAsync(request, cancellationToken)
            : Task.FromResult<IActionResult>(NotFound());
}
