using ShopFlow.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization; // Cung cấp [Authorize] để yêu cầu đăng nhập.
using System.Security.Claims; // Cung cấp tên claim chứa role.
using ShopFlow.Api.Dtos.Auth;
using ShopFlow.Api.Exceptions;
using ShopFlow.Api.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace ShopFlow.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        try
        {
            var response = await _authService.RegisterAsync(request);
            return StatusCode(StatusCodes.Status201Created, response);
        }
        catch (EmailAlreadyExistsException ex)
        {
            return ApiProblem.Result(HttpContext, 409, "EMAIL_EXISTS", ex.Message);
        }
        catch (ArgumentException ex)
        {
            return ApiProblem.Validation(HttpContext, ex.Message);
        }
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var response = await _authService.LoginAsync(request);
        if (response == null)
        {
            return ApiProblem.Result(HttpContext, 401, "INVALID_CREDENTIALS", "Email hoặc mật khẩu không đúng");
        }

        return Ok(response);
    }

    [Authorize] // Chỉ cho phép truy cập khi JWT đã được xác thực thành công.
    [HttpGet("me")] // GET /api/auth/me; token gửi qua header, không cần body đăng nhập.
    public async Task<IActionResult> Me()
    {
        var subject = User.FindFirst("sub")?.Value; // Lấy UserId từ claim sub của token.
        var role = User.FindFirst(ClaimTypes.Role)?.Value; // Lấy role từ token đã xác thực.

        if (!int.TryParse(subject, out var userId) || userId <= 0 || string.IsNullOrWhiteSpace(role)) // Kiểm tra danh tính có đủ dữ liệu hợp lệ.
        {
            return Unauthorized(); // Từ chối nếu thiếu hoặc sai định dạng claim cần thiết.
        }

        var response = await _authService.GetProfileAsync(userId);
        if (response == null)
        {
            return ApiProblem.Result(HttpContext, 404, "NOT_FOUND", "Không tìm thấy tài khoản.");
        }

        return Ok(response);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("admin-check")]

    public IActionResult AdminInfo()
    {
        var subject = User.FindFirst("sub")?.Value; // Lấy UserId từ claim sub của token.
        var role = User.FindFirst(ClaimTypes.Role)?.Value; // Lấy role từ token đã xác thực.

        if (!int.TryParse(subject, out var userId) || userId <= 0 || string.IsNullOrWhiteSpace(role))
        {
            return Unauthorized();
        }

        return Ok(new { message = "Ban co quyen Admin" }); // 
    }

    [Authorize]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        var subject = User.FindFirst("sub")?.Value; // Lấy UserId từ claim sub của token.
        var role = User.FindFirst(ClaimTypes.Role)?.Value; // Lấy role từ token đã xác thực.
        if (!int.TryParse(subject, out var userId) || userId <= 0 || string.IsNullOrWhiteSpace(role))
        {
            return Unauthorized();
        }

        try
        {
            var response = await _authService.UpdateProfile(userId, request);
            if (response == null)
            {
                return ApiProblem.Result(HttpContext, 404, "NOT_FOUND", "Không tìm thấy tài khoản.");
            }

            return Ok(response);
        }
        catch (EmailAlreadyExistsException ex)
        {
            return ApiProblem.Result(HttpContext, 409, "EMAIL_EXISTS", ex.Message);
        }
        catch (ArgumentException ex)
        {
            return ApiProblem.Validation(HttpContext, ex.Message);
        }
    }
}
