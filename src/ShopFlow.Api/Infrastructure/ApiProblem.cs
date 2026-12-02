
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ShopFlow.Api.Infrastructure;

public static class ApiProblem
{
    public static ProblemDetails Create(HttpContext httpContext, int status)
    {
        var (code, title, detail) = status switch
        {
            400 => ("VALIDATION_ERROR", "Dữ liệu không hợp lệ", "Vui lòng kiểm tra dữ liệu gửi lên."),
            401 => ("UNAUTHORIZED", "Chưa xác thực", "Vui lòng đăng nhập bằng tài khoản hợp lệ."),
            403 => ("FORBIDDEN", "Không có quyền truy cập", "Tài khoản không có quyền thực hiện thao tác này."),
            404 => ("NOT_FOUND", "Không tìm thấy", "Tài nguyên không tồn tại hoặc không thể truy cập."),
            405 => ("METHOD_NOT_ALLOWED", "Phương thức không được hỗ trợ", "Phương thức HTTP không phù hợp với đường dẫn này."),
            409 => ("CONFLICT", "Xung đột dữ liệu", "Không thể thực hiện thao tác với dữ liệu hiện tại."),
            413 => ("PAYLOAD_TOO_LARGE", "Dữ liệu quá lớn", "Vui lòng giảm kích thước dữ liệu gửi lên."),
            415 => ("UNSUPPORTED_MEDIA_TYPE", "Định dạng không được hỗ trợ", "Vui lòng kiểm tra Content-Type của request."),
            429 => ("RATE_LIMITED", "Quá nhiều yêu cầu", "Vui lòng chờ trước khi thử lại."),
            503 => ("SERVICE_UNAVAILABLE", "Dịch vụ chưa khả dụng", "Vui lòng thử lại sau."),
            504 => ("AI_TIMEOUT", "Hết thời gian xử lý", "Trợ lý phản hồi quá thời gian cho phép."),
            _ => ("INTERNAL_ERROR", "Lỗi hệ thống", "Chưa thể xử lý yêu cầu. Vui lòng thử lại sau.")
        };
        return Create(httpContext, status, code, title, detail);
    }

    public static ObjectResult Result(HttpContext httpContext, int status, string code, string detail)
    {
        var problem = Create(httpContext, status);
        problem.Extensions["code"] = code;
        problem.Detail = detail;
        return ToResult(problem);
    }

    public static ObjectResult Validation(HttpContext httpContext, string detail, string field = "")
        => ToResult(CreateValidation(httpContext, new Dictionary<string, string[]> { [field] = [detail] }));

    public static ValidationProblemDetails CreateValidation(HttpContext httpContext, IDictionary<string, string[]> errors)
    {
        var common = Create(httpContext, StatusCodes.Status400BadRequest);
        return new ValidationProblemDetails(errors)
        {
            Type = common.Type,
            Title = common.Title,
            Status = common.Status,
            Detail = common.Detail,
            Instance = common.Instance,
            Extensions = common.Extensions
        };
    }

    public static ObjectResult ToResult(ProblemDetails problem) => new(problem)
    {
        StatusCode = problem.Status,
        ContentTypes = { "application/problem+json" }
    };

    public static Task WriteAsync(HttpContext httpContext, ProblemDetails problem)
    {
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return httpContext.Response.WriteAsJsonAsync(problem,
            options: null, contentType: "application/problem+json", cancellationToken: httpContext.RequestAborted);
    }

    public static ProblemDetails Create(
        HttpContext httpContext,
        int status,
        string code,
        string title,
        string detail)
    {
        return new ProblemDetails
        {
            Type = "about:blank",
            Title = title,
            Status = status,
            Detail = detail,
            Instance = httpContext.Request.PathBase.Add(httpContext.Request.Path).Value,
            Extensions =
            {
                ["code"] = code,
                ["traceId"] = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier
            }
        };
    }
}
