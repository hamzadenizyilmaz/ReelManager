using Microsoft.AspNetCore.RateLimiting;
using ReelManager.DTOs;
using ReelManager.Infrastructure.Authentication;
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
            SessionCookie.Append(HttpContext, _authOptions.CurrentValue.Cookie, result.Data.CookieToken);
        }

        return Ok(ApiResponse<LoginResultDto>.Ok(result.Data.Payload, result.Message, CorrelationId));
    }

    [HttpPost("logout")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (CurrentUserId.HasValue)
        {
            var sid = User.FindFirstValue("sid");
            await _auth.LogoutAsync(CurrentUserId.Value, sid, ct);
        }

        SessionCookie.Delete(HttpContext, _authOptions.CurrentValue.Cookie);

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
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request,
        [FromServices] PasswordResetService recovery, CancellationToken ct) =>
        FromResult(await recovery.RequestAsync(request.Email, ct));

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request,
        [FromServices] PasswordResetService recovery, CancellationToken ct) =>
        FromResult(await recovery.ResetAsync(request, ct));

    [HttpPost("mfa/setup")]
    [Authorize(Policy = "UserSession")]
    public async Task<IActionResult> SetupMfa(CancellationToken ct)
    {
        var result = await _auth.BeginMfaSetupAsync(CurrentUserId!.Value, ct);
        return FromResult(result);
    }

    [HttpPost("mfa/verify")]
    [Authorize(Policy = "UserSession")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> VerifyMfa([FromBody] MfaVerifyRequest request, CancellationToken ct)
    {
        var result = await _auth.VerifyAndEnableMfaAsync(CurrentUserId!.Value, request.Code, ct);
        return FromResult(result);
    }

    [HttpPost("mfa/disable")]
    [Authorize(Policy = "UserSession")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> DisableMfa([FromBody] DisableMfaRequest request, CancellationToken ct)
    {
        var result = await _auth.DisableMfaAsync(CurrentUserId!.Value, request.CurrentPassword, ct);
        return FromResult(result);
    }
}
