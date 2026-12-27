using System.ComponentModel.DataAnnotations;

namespace ReelManager.DTOs;

public sealed class LoginRequest
{
    [Required] public string Identifier { get; set; } = string.Empty; // Email or Username
    [Required] public string Password { get; set; } = string.Empty;
    public string? TotpCode { get; set; }
    public string? RecoveryCode { get; set; }
    public string ClientType { get; set; } = "web"; // web | desktop | cli
    public string? DeviceName { get; set; }
}

public sealed record AuthUserDto(
    long Id,
    string Username,
    string Email,
    string FirstName,
    string LastName,
    bool MfaEnabled,
    bool MustChangePassword,
    string Language,
    string Theme,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public sealed record LoginResultDto(
    bool Authenticated,
    bool MfaRequired,
    bool MustChangePassword,
    AuthUserDto? User,
    string? AccessToken,
    string? RefreshToken,
    DateTime? ExpiresAtUtc,
    string? SessionId);

public sealed class RefreshRequest
{
    public string? RefreshToken { get; set; }
    public string ClientType { get; set; } = "desktop";
}

public sealed class ForgotPasswordRequest
{
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
}

public sealed class ResetPasswordRequest
{
    [Required] public string Token { get; set; } = string.Empty;
    [Required, MinLength(10)] public string NewPassword { get; set; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [Required] public string CurrentPassword { get; set; } = string.Empty;
    [Required, MinLength(10)] public string NewPassword { get; set; } = string.Empty;
}

public sealed class UpdateProfileRequest
{
    [Required] public string FirstName { get; set; } = string.Empty;
    [Required] public string LastName { get; set; } = string.Empty;
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = "system";
}

public sealed class DisableMfaRequest
{
    [Required] public string CurrentPassword { get; set; } = string.Empty;
}

public sealed class MfaVerifyRequest
{
    [Required] public string Code { get; set; } = string.Empty;
}

public sealed record MfaSetupDto(
    string SecretKey,
    string OtpAuthUri,
    string QrPng,
    IReadOnlyList<string> RecoveryCodes);

public sealed record UserSessionDto(
    string SessionId,
    string ClientType,
    string? DeviceName,
    string? IpAddress,
    string? UserAgent,
    DateTime CreatedAt,
    DateTime LastActivityAt,
    DateTime ExpiresAt,
    bool IsCurrent);
