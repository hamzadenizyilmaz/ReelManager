using ReelManager.DTOs;
using ReelManager.Services.Authentication;

namespace ReelManager.Controllers.API;

[Route("api/account")]
[Authorize(Policy = "UserSession")]
public sealed class AccountController : BaseApiController
{
    private readonly AuthService _auth;

    public AccountController(AuthService auth) => _auth = auth;

    [HttpGet]
    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken ct)
    {
        var result = await _auth.GetCurrentUserAsync(CurrentUserId!.Value, ct);
        return FromResult(result);
    }

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        var result = await _auth.UpdateProfileAsync(CurrentUserId!.Value, request, ct);
        return FromResult(result);
    }

    [HttpPost("security/change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var result = await _auth.ChangePasswordAsync(CurrentUserId!.Value, request, ct);
        return FromResult(result);
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions(CancellationToken ct)
    {
        var sid = User.FindFirstValue("sid");
        var result = await _auth.GetSessionsAsync(CurrentUserId!.Value, sid, ct);
        return FromResult(result);
    }

    [HttpDelete("sessions/{sessionId}")]
    public async Task<IActionResult> RevokeSession(string sessionId, CancellationToken ct)
    {
        var result = await _auth.RevokeSessionAsync(CurrentUserId!.Value, sessionId, ct);
        return FromResult(result);
    }
}
