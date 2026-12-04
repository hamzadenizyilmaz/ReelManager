using Microsoft.AspNetCore.RateLimiting;
using ReelManager.DTOs;
using ReelManager.Services.Authentication;

namespace ReelManager.Controllers.API;

[Route("api/auth")]
public sealed class AuthController : BaseApiController
{
    private readonly AuthService _auth;
    private readonly IOptionsMonitor<AuthenticationOptions> _authOptions;

    public AuthController(AuthService auth, IOptionsMonitor<AuthenticationOptions> authOptions)
    {
        _auth = auth;
        _authOptions = authOptions;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await _auth.LoginAsync(request, ClientIp, UserAgent, ct);
        if (!result.Succeeded)
            return FromResult(ServiceResult<LoginResultDto>.Fail(result.Code!, result.Message!, result.StatusCode, result.Errors));

        if (!string.IsNullOrWhiteSpace(result.Data.CookieToken))
        {
            var authOpts = _authOptions.CurrentValue;
            Response.Cookies.Append(authOpts.Cookie.Name, result.Data.CookieToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                Expires = DateTimeOffset.UtcNow.AddMinutes(Math.Max(15, authOpts.Cookie.ExpirationMinutes))
            });
        }

        return Ok(ApiResponse<LoginResultDto>.Ok(result.Data.Payload, result.Message, CorrelationId));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (CurrentUserId.HasValue)
        {
            var sid = User.FindFirstValue("sid");
            await _auth.LogoutAsync(CurrentUserId.Value, sid, ct);
        }

        Response.Cookies.Delete(_authOptions.CurrentValue.Cookie.Name, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });

        return Ok(ApiResponse.Ok("Logged out successfully.", CorrelationId));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken ct)
    {
        var result = await _auth.RefreshTokenAsync(request, ClientIp, UserAgent, ct);
        return FromResult(result);
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public IActionResult ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        // Always return uniform response to prevent user enumeration
        return Ok(ApiResponse.Ok("If an account with that email exists, password reset instructions have been processed.", CorrelationId));
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public IActionResult ResetPassword([FromBody] ResetPasswordRequest request)
    {
        return StatusCode(400, new ErrorResponse
        {
            Status = 400,
            Code = "INVALID_RESET_TOKEN",
            Title = "Invalid or Expired Reset Token",
            Detail = "The provided password reset token is invalid or has expired.",
            CorrelationId = CorrelationId
        });
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    public async Task<IActionResult> SetupMfa(CancellationToken ct)
    {
        var result = await _auth.BeginMfaSetupAsync(CurrentUserId!.Value, ct);
        return FromResult(result);
    }

    [HttpPost("mfa/verify")]
    [Authorize]
    public async Task<IActionResult> VerifyMfa([FromBody] MfaVerifyRequest request, CancellationToken ct)
    {
        var result = await _auth.VerifyAndEnableMfaAsync(CurrentUserId!.Value, request.Code, ct);
        return FromResult(result);
    }

    [HttpPost("mfa/disable")]
    [Authorize]
    public async Task<IActionResult> DisableMfa(CancellationToken ct)
    {
        var result = await _auth.DisableMfaAsync(CurrentUserId!.Value, ct);
        return FromResult(result);
    }
}
