using Microsoft.AspNetCore.Diagnostics;

namespace ShopFlow.Api.Infrastructure;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var status = exception is BadHttpRequestException badRequest
            ? badRequest.StatusCode : StatusCodes.Status500InternalServerError;
        var problem = ApiProblem.Create(httpContext, status);

        // Không log exception/message vì lỗi từ database hoặc provider có thể chứa dữ liệu riêng.
        logger.LogError("Request failed: {ExceptionType}; status {Status}; traceId {TraceId}",
            exception.GetType().Name, status, problem.Extensions["traceId"]);
        await ApiProblem.WriteAsync(httpContext, problem);
        return true;
    }
}
