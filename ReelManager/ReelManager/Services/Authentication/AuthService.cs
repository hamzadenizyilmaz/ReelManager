using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using OtpNet;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.DTOs;

namespace ReelManager.Services.Authentication;

public sealed class AuthService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAppSettingsService _settings;
    private readonly IOptionsMonitor<AuthenticationOptions> _authOptions;
    private readonly IOptionsMonitor<SecurityOptions> _securityOptions;
    private readonly IDataProtector _mfaProtector;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IDbConnectionFactory dbFactory,
        IAppSettingsService settings,
        IOptionsMonitor<AuthenticationOptions> authOptions,
        IOptionsMonitor<SecurityOptions> securityOptions,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<AuthService> logger)
    {
        _dbFactory = dbFactory;
        _settings = settings;
        _authOptions = authOptions;
        _securityOptions = securityOptions;
        _mfaProtector = dataProtectionProvider.CreateProtector("ReelManager.MFA.Secret.v1");
        _logger = logger;
    }

    public async Task<ServiceResult<(LoginResultDto Payload, string? CookieToken)>> LoginAsync(
        LoginRequest req, string ipAddress, string userAgent, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var identifier = req.Identifier.Trim().ToLowerInvariant();

        var user = await conn.QuerySingleOrDefaultAsync<UserRow>(
            @"SELECT Id, Username, Email, FirstName, LastName, PasswordHash, SecurityStamp,
                     IsActive, IsLockedOut, LockedOutUntil, FailedLoginCount, MustChangePassword,
                     MfaEnabled, MfaSecretProtected, Language, Theme
              FROM Users
              WHERE LOWER(Email) = @Id OR LOWER(Username) = @Id",
            new { Id = identifier });

        if (user is null)
        {
            await LogSecurityEventAsync(conn, null, "LOGIN_FAILED_UNKNOWN_USER", "warning", ipAddress, userAgent, new { identifier });
            return Failure<(LoginResultDto, string?)>("INVALID_CREDENTIALS", "Invalid email/username or password.", 401);
        }

        if (!user.IsActive)
            return Failure<(LoginResultDto, string?)>("ACCOUNT_DISABLED", "Account is disabled.", 403);

        if (user.IsLockedOut && user.LockedOutUntil.HasValue && user.LockedOutUntil.Value > DateTime.UtcNow)
            return Failure<(LoginResultDto, string?)>("ACCOUNT_LOCKED", "Account is temporarily locked due to failed login attempts.", 423);

        var (valid, needsRehash) = SecurityHelper.VerifyPassword(req.Password, user.PasswordHash);
        if (!valid)
        {
            var sec = _securityOptions.CurrentValue;
            var fails = user.FailedLoginCount + 1;
            var lockAccount = fails >= sec.MaximumLoginAttempts;
            DateTime? lockUntil = lockAccount ? DateTime.UtcNow.AddMinutes(sec.LockoutMinutes) : null;

            await conn.ExecuteAsync(
                @"UPDATE Users SET FailedLoginCount = @Fails, IsLockedOut = @Locked, LockedOutUntil = @Until, UpdatedAt = @Now WHERE Id = @Id",
                new { Fails = fails, Locked = lockAccount ? 1 : 0, Until = lockUntil, Now = DateTime.UtcNow, user.Id });

            await LogSecurityEventAsync(conn, user.Id, lockAccount ? "ACCOUNT_LOCKED" : "LOGIN_FAILED", "warning", ipAddress, userAgent, new { fails });
            return Failure<(LoginResultDto, string?)>("INVALID_CREDENTIALS", "Invalid email/username or password.", 401);
        }

        // MFA check if enabled
        if (user.MfaEnabled)
        {
            var mfaPassed = false;
            if (!string.IsNullOrWhiteSpace(req.TotpCode) && !string.IsNullOrWhiteSpace(user.MfaSecretProtected))
            {
                var secret = _mfaProtector.Unprotect(user.MfaSecretProtected);
                var totp = new Totp(Base32Encoding.ToBytes(secret));
                mfaPassed = totp.VerifyTotp(req.TotpCode.Trim(), out _, new VerificationWindow(1, 1));
            }
            else if (!string.IsNullOrWhiteSpace(req.RecoveryCode))
            {
                var hash = SecurityHelper.Sha256Hex(req.RecoveryCode.Trim().ToUpperInvariant());
                var codeId = await conn.ExecuteScalarAsync<long?>(
                    "SELECT Id FROM RecoveryCodes WHERE UserId = @UserId AND CodeHash = @Hash AND UsedAt IS NULL",
                    new { UserId = user.Id, Hash = hash });
                if (codeId.HasValue)
                {
                    await conn.ExecuteAsync("UPDATE RecoveryCodes SET UsedAt = @Now WHERE Id = @Id", new { Now = DateTime.UtcNow, Id = codeId.Value });
                    mfaPassed = true;
                }
            }

            if (!mfaPassed)
            {
                if (string.IsNullOrWhiteSpace(req.TotpCode) && string.IsNullOrWhiteSpace(req.RecoveryCode))
                {
                    return Success((new LoginResultDto(false, true, user.MustChangePassword, null, null, null, null, null), (string?)null), "MFA verification required.");
                }
                await LogSecurityEventAsync(conn, user.Id, "MFA_FAILED", "warning", ipAddress, userAgent, null);
                return Failure<(LoginResultDto, string?)>("INVALID_MFA_CODE", "Invalid two-factor authentication or recovery code.", 401);
            }
        }

        var now = DateTime.UtcNow;
        var newHash = needsRehash ? SecurityHelper.HashPassword(req.Password) : user.PasswordHash;
        await conn.ExecuteAsync(
            @"UPDATE Users SET PasswordHash = @Hash, FailedLoginCount = 0, IsLockedOut = 0, LockedOutUntil = NULL,
                               LastLoginAt = @Now, LastLoginIp = @Ip, UpdatedAt = @Now WHERE Id = @Id",
            new { Hash = newHash, Now = now, Ip = ipAddress, user.Id });

        var (roles, permissions) = await GetUserRolesAndPermissionsAsync(conn, user.Id);
        var sessionId = SecurityHelper.GenerateSecureToken(24);
        var clientType = req.ClientType?.ToLowerInvariant() is "desktop" or "cli" ? req.ClientType.ToLowerInvariant() : "web";
        var sessionExpires = now.AddDays(_authOptions.CurrentValue.Jwt.RefreshTokenExpirationDays);

        await conn.ExecuteAsync(
            @"INSERT INTO UserSessions (SessionId, UserId, ClientType, DeviceName, IpAddress, UserAgent, CreatedAt, LastActivityAt, ExpiresAt)
              VALUES (@SessionId, @UserId, @ClientType, @DeviceName, @Ip, @Ua, @Now, @Now, @Exp)",
            new { SessionId = sessionId, UserId = user.Id, ClientType = clientType, req.DeviceName, Ip = ipAddress, Ua = userAgent, Now = now, Exp = sessionExpires });

        var (jwt, jwtExpires) = GenerateJwt(user, sessionId, roles, permissions);
        string? refreshToken = null;

        if (clientType != "web")
        {
            refreshToken = SecurityHelper.GenerateSecureToken(48);
            var familyId = SecurityHelper.GenerateSecureToken(16);
            await conn.ExecuteAsync(
                @"INSERT INTO RefreshTokens (TokenHash, FamilyId, SessionId, UserId, ExpiresAt, CreatedAt)
                  VALUES (@Hash, @FamilyId, @SessionId, @UserId, @Exp, @Now)",
                new { Hash = SecurityHelper.Sha256Hex(refreshToken), FamilyId = familyId, SessionId = sessionId, UserId = user.Id, Exp = sessionExpires, Now = now });
        }

        await LogSecurityEventAsync(conn, user.Id, "LOGIN_SUCCESS", "info", ipAddress, userAgent, new { clientType, sessionId });

        var authUser = new AuthUserDto(user.Id, user.Username, user.Email, user.FirstName, user.LastName,
            user.MfaEnabled, user.MustChangePassword, user.Language, user.Theme, roles, permissions);

        // For web clients, token is delivered ONLY via HttpOnly cookie, never in JSON response body.
        var payload = new LoginResultDto(
            Authenticated: true,
            MfaRequired: false,
            MustChangePassword: user.MustChangePassword,
            User: authUser,
            AccessToken: clientType == "web" ? null : jwt,
            RefreshToken: refreshToken,
            ExpiresAtUtc: jwtExpires,
            SessionId: sessionId);

        return Success((payload, clientType == "web" ? jwt : null));
    }

    public async Task<ServiceResult<LoginResultDto>> RefreshTokenAsync(RefreshRequest req, string ipAddress, string userAgent, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.RefreshToken))
            return Failure<LoginResultDto>("INVALID_REFRESH_TOKEN", "Refresh token is required.", 401);

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var hash = SecurityHelper.Sha256Hex(req.RefreshToken.Trim());
        var tokenRow = await conn.QuerySingleOrDefaultAsync<RefreshTokenRow>(
            "SELECT Id, TokenHash, FamilyId, SessionId, UserId, ExpiresAt, UsedAt, RevokedAt FROM RefreshTokens WHERE TokenHash = @Hash",
            new { Hash = hash });

        if (tokenRow is null || tokenRow.RevokedAt.HasValue || tokenRow.ExpiresAt < DateTime.UtcNow)
            return Failure<LoginResultDto>("INVALID_REFRESH_TOKEN", "Refresh token is invalid or expired.", 401);

        // Refresh token reuse detection -> revoke entire family & session immediately
        if (tokenRow.UsedAt.HasValue)
        {
            var nowRevoke = DateTime.UtcNow;
            await conn.ExecuteAsync("UPDATE RefreshTokens SET RevokedAt = @Now WHERE FamilyId = @FamilyId", new { Now = nowRevoke, tokenRow.FamilyId });
            await conn.ExecuteAsync("UPDATE UserSessions SET RevokedAt = @Now WHERE SessionId = @SessionId", new { Now = nowRevoke, tokenRow.SessionId });
            await LogSecurityEventAsync(conn, tokenRow.UserId, "REFRESH_TOKEN_REUSE_DETECTED", "critical", ipAddress, userAgent, new { tokenRow.FamilyId });
            return Failure<LoginResultDto>("TOKEN_REUSE_DETECTED", "Token reuse detected. Session has been revoked.", 401);
        }

        var user = await conn.QuerySingleOrDefaultAsync<UserRow>(
            @"SELECT Id, Username, Email, FirstName, LastName, PasswordHash, SecurityStamp,
                     IsActive, IsLockedOut, LockedOutUntil, FailedLoginCount, MustChangePassword,
                     MfaEnabled, MfaSecretProtected, Language, Theme
              FROM Users WHERE Id = @Id",
            new { Id = tokenRow.UserId });

        if (user is null || !user.IsActive)
            return Failure<LoginResultDto>("ACCOUNT_DISABLED", "Account is unavailable.", 401);

        var now = DateTime.UtcNow;
        var newRefresh = SecurityHelper.GenerateSecureToken(48);
        var newRefreshHash = SecurityHelper.Sha256Hex(newRefresh);
        var newExpires = now.AddDays(_authOptions.CurrentValue.Jwt.RefreshTokenExpirationDays);

        await conn.ExecuteAsync(
            "UPDATE RefreshTokens SET UsedAt = @Now, ReplacedByTokenHash = @NextHash WHERE Id = @Id",
            new { Now = now, NextHash = newRefreshHash, tokenRow.Id });

        await conn.ExecuteAsync(
            @"INSERT INTO RefreshTokens (TokenHash, FamilyId, SessionId, UserId, ExpiresAt, CreatedAt)
              VALUES (@Hash, @FamilyId, @SessionId, @UserId, @Exp, @Now)",
            new { Hash = newRefreshHash, tokenRow.FamilyId, tokenRow.SessionId, tokenRow.UserId, Exp = newExpires, Now = now });

        await conn.ExecuteAsync(
            "UPDATE UserSessions SET LastActivityAt = @Now, ExpiresAt = @Exp WHERE SessionId = @SessionId",
            new { Now = now, Exp = newExpires, tokenRow.SessionId });

        var (roles, permissions) = await GetUserRolesAndPermissionsAsync(conn, user.Id);
        var (jwt, jwtExpires) = GenerateJwt(user, tokenRow.SessionId, roles, permissions);

        var authUser = new AuthUserDto(user.Id, user.Username, user.Email, user.FirstName, user.LastName,
            user.MfaEnabled, user.MustChangePassword, user.Language, user.Theme, roles, permissions);

        return Success(new LoginResultDto(true, false, user.MustChangePassword, authUser, jwt, newRefresh, jwtExpires, tokenRow.SessionId));
    }

    public async Task<ServiceResult> LogoutAsync(long userId, string? sessionId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            await conn.ExecuteAsync("UPDATE UserSessions SET RevokedAt = @Now WHERE SessionId = @SessionId AND UserId = @UserId",
                new { Now = now, SessionId = sessionId, UserId = userId });
            await conn.ExecuteAsync("UPDATE RefreshTokens SET RevokedAt = @Now WHERE SessionId = @SessionId AND UserId = @UserId",
                new { Now = now, SessionId = sessionId, UserId = userId });
        }
        return Success("Logged out.");
    }

    public async Task<ServiceResult<AuthUserDto>> GetCurrentUserAsync(long userId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var user = await conn.QuerySingleOrDefaultAsync<UserRow>(
            @"SELECT Id, Username, Email, FirstName, LastName, PasswordHash, SecurityStamp,
                     IsActive, IsLockedOut, LockedOutUntil, FailedLoginCount, MustChangePassword,
                     MfaEnabled, MfaSecretProtected, Language, Theme
              FROM Users WHERE Id = @Id",
            new { Id = userId });

        if (user is null || !user.IsActive)
            return Failure<AuthUserDto>("UNAUTHORIZED", "User not found or inactive.", 401);

        var (roles, permissions) = await GetUserRolesAndPermissionsAsync(conn, user.Id);
        return Success(new AuthUserDto(user.Id, user.Username, user.Email, user.FirstName, user.LastName,
            user.MfaEnabled, user.MustChangePassword, user.Language, user.Theme, roles, permissions));
    }

    public async Task<ServiceResult<MfaSetupDto>> BeginMfaSetupAsync(long userId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var email = await conn.ExecuteScalarAsync<string?>("SELECT Email FROM Users WHERE Id = @Id", new { Id = userId });
        if (string.IsNullOrWhiteSpace(email))
            return Failure<MfaSetupDto>("NOT_FOUND", "User not found.", 404);

        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var base32Secret = Base32Encoding.ToString(secretBytes);
        var protectedSecret = _mfaProtector.Protect(base32Secret);

        await conn.ExecuteAsync(
            "UPDATE Users SET MfaSecretProtected = @Secret, UpdatedAt = @Now WHERE Id = @Id",
            new { Secret = protectedSecret, Now = DateTime.UtcNow, Id = userId });

        var recoveryCodes = Enumerable.Range(0, 8)
            .Select(_ => $"{SecurityHelper.GenerateCode("RM", 2)}-{SecurityHelper.GenerateCode("RC", 2)}".ToUpperInvariant())
            .ToList();

        await conn.ExecuteAsync("DELETE FROM RecoveryCodes WHERE UserId = @Id", new { Id = userId });
        foreach (var code in recoveryCodes)
        {
            await conn.ExecuteAsync(
                "INSERT INTO RecoveryCodes (UserId, CodeHash, CreatedAt) VALUES (@UserId, @Hash, @Now)",
                new { UserId = userId, Hash = SecurityHelper.Sha256Hex(code), Now = DateTime.UtcNow });
        }

        var issuer = Uri.EscapeDataString(_authOptions.CurrentValue.Mfa.Issuer);
        var label = Uri.EscapeDataString(email);
        var uri = $"otpauth://totp/{issuer}:{label}?secret={base32Secret}&issuer={issuer}&digits=6&period=30";

        return Success(new MfaSetupDto(base32Secret, uri, recoveryCodes));
    }

    public async Task<ServiceResult> VerifyAndEnableMfaAsync(long userId, string code, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var protectedSecret = await conn.ExecuteScalarAsync<string?>("SELECT MfaSecretProtected FROM Users WHERE Id = @Id", new { Id = userId });
        if (string.IsNullOrWhiteSpace(protectedSecret))
            return Failure("MFA_NOT_INITIALIZED", "Start MFA setup first.", 400);

        var secret = _mfaProtector.Unprotect(protectedSecret);
        var totp = new Totp(Base32Encoding.ToBytes(secret));
        if (!totp.VerifyTotp(code.Trim(), out _, new VerificationWindow(1, 1)))
            return Failure("INVALID_MFA_CODE", "Verification code is invalid.", 422);

        await conn.ExecuteAsync("UPDATE Users SET MfaEnabled = 1, UpdatedAt = @Now WHERE Id = @Id", new { Now = DateTime.UtcNow, Id = userId });
        return Success("Two-factor authentication enabled.");
    }

    public async Task<ServiceResult> DisableMfaAsync(long userId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("UPDATE Users SET MfaEnabled = 0, MfaSecretProtected = NULL, UpdatedAt = @Now WHERE Id = @Id",
            new { Now = DateTime.UtcNow, Id = userId });
        await conn.ExecuteAsync("DELETE FROM RecoveryCodes WHERE UserId = @Id", new { Id = userId });
        return Success("Two-factor authentication disabled.");
    }

    public async Task<ServiceResult> ChangePasswordAsync(long userId, ChangePasswordRequest req, CancellationToken ct)
    {
        var minLen = _securityOptions.CurrentValue.PasswordPolicy.MinimumLength;
        if (req.NewPassword.Length < minLen)
            return Failure("WEAK_PASSWORD", $"Password must be at least {minLen} characters.", 422);

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var currentHash = await conn.ExecuteScalarAsync<string?>("SELECT PasswordHash FROM Users WHERE Id = @Id", new { Id = userId });
        if (string.IsNullOrWhiteSpace(currentHash))
            return Failure("NOT_FOUND", "User not found.", 404);

        var (valid, _) = SecurityHelper.VerifyPassword(req.CurrentPassword, currentHash);
        if (!valid)
            return Failure("INVALID_PASSWORD", "Current password is incorrect.", 400);

        var newHash = SecurityHelper.HashPassword(req.NewPassword);
        var newStamp = SecurityHelper.GenerateSecureToken(16);
        await conn.ExecuteAsync(
            "UPDATE Users SET PasswordHash = @Hash, SecurityStamp = @Stamp, MustChangePassword = 0, UpdatedAt = @Now WHERE Id = @Id",
            new { Hash = newHash, Stamp = newStamp, Now = DateTime.UtcNow, Id = userId });

        return Success("Password changed successfully.");
    }

    public async Task<ServiceResult> UpdateProfileAsync(long userId, UpdateProfileRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            "UPDATE Users SET FirstName = @FirstName, LastName = @LastName, Language = @Language, Theme = @Theme, UpdatedAt = @Now WHERE Id = @Id",
            new { FirstName = req.FirstName.Trim(), LastName = req.LastName.Trim(), req.Language, req.Theme, Now = DateTime.UtcNow, Id = userId });
        return Success("Profile updated.");
    }

    public async Task<ServiceResult<IReadOnlyList<UserSessionDto>>> GetSessionsAsync(long userId, string? currentSessionId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<UserSessionRow>(
            @"SELECT SessionId, ClientType, DeviceName, IpAddress, UserAgent, CreatedAt, LastActivityAt, ExpiresAt
              FROM UserSessions WHERE UserId = @UserId AND RevokedAt IS NULL AND ExpiresAt > @Now
              ORDER BY LastActivityAt DESC",
            new { UserId = userId, Now = DateTime.UtcNow });

        var list = rows.Select(r => new UserSessionDto(
            r.SessionId, r.ClientType, r.DeviceName, r.IpAddress, r.UserAgent,
            r.CreatedAt, r.LastActivityAt, r.ExpiresAt,
            string.Equals(r.SessionId, currentSessionId, StringComparison.Ordinal))).ToList();

        return Success<IReadOnlyList<UserSessionDto>>(list);
    }

    public async Task<ServiceResult> RevokeSessionAsync(long userId, string sessionId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        await conn.ExecuteAsync("UPDATE UserSessions SET RevokedAt = @Now WHERE SessionId = @SessionId AND UserId = @UserId",
            new { Now = now, SessionId = sessionId, UserId = userId });
        await conn.ExecuteAsync("UPDATE RefreshTokens SET RevokedAt = @Now WHERE SessionId = @SessionId AND UserId = @UserId",
            new { Now = now, SessionId = sessionId, UserId = userId });
        return Success("Session revoked.");
    }

    public async Task<bool> ValidateSessionAndStampAsync(long userId, string? sessionId, string? securityStamp)
    {
        if (!_settings.IsInstalled) return false;
        try
        {
            await using var conn = await _dbFactory.OpenConnectionAsync();
            var userStamp = await conn.ExecuteScalarAsync<string?>(
                "SELECT SecurityStamp FROM Users WHERE Id = @Id AND IsActive = 1", new { Id = userId });
            if (string.IsNullOrWhiteSpace(userStamp) || userStamp != securityStamp)
                return false;

            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                var active = await conn.ExecuteScalarAsync<long>(
                    "SELECT COUNT(1) FROM UserSessions WHERE SessionId = @SessionId AND UserId = @UserId AND RevokedAt IS NULL AND ExpiresAt > @Now",
                    new { SessionId = sessionId, UserId = userId, Now = DateTime.UtcNow });
                return active > 0;
            }
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Session validation error for user {UserId}", userId);
            return false;
        }
    }

    private (string Token, DateTime ExpiresAt) GenerateJwt(UserRow user, string sessionId, IReadOnlyList<string> roles, IReadOnlyList<string> permissions)
    {
        var jwtOpts = _authOptions.CurrentValue.Jwt;
        var signingKey = _settings.JwtSigningKey;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.Username),
            new("sid", sessionId),
            new("sstamp", user.SecurityStamp)
        };

        foreach (var role in roles)
            claims.Add(new Claim(ClaimTypes.Role, role));
        foreach (var perm in permissions)
            claims.Add(new Claim("perm", perm));

        var expires = DateTime.UtcNow.AddMinutes(Math.Max(5, jwtOpts.AccessTokenExpirationMinutes));
        var token = new JwtSecurityToken(
            issuer: jwtOpts.Issuer,
            audience: jwtOpts.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    private static async Task<(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions)> GetUserRolesAndPermissionsAsync(IDbConnection conn, long userId)
    {
        var roles = (await conn.QueryAsync<string>(
            @"SELECT r.Name FROM Roles r INNER JOIN UserRoles ur ON ur.RoleId = r.Id WHERE ur.UserId = @UserId",
            new { UserId = userId })).ToList();

        var perms = (await conn.QueryAsync<string>(
            @"SELECT DISTINCT p.Code
              FROM Permissions p
              INNER JOIN RolePermissions rp ON rp.PermissionId = p.Id
              INNER JOIN UserRoles ur ON ur.RoleId = rp.RoleId
              WHERE ur.UserId = @UserId",
            new { UserId = userId })).ToList();

        return (roles, perms);
    }

    private static Task LogSecurityEventAsync(IDbConnection conn, long? userId, string eventType, string severity, string ip, string ua, object? details) =>
        conn.ExecuteAsync(
            @"INSERT INTO SecurityEvents (UserId, EventType, Severity, IpAddress, UserAgent, DetailsJson, CreatedAt)
              VALUES (@UserId, @EventType, @Severity, @Ip, @Ua, @Details, @Now)",
            new
            {
                UserId = userId,
                EventType = eventType,
                Severity = severity,
                Ip = ip,
                Ua = ua,
                Details = details is null ? null : JsonSerializer.Serialize(details, JsonDefaults.Web),
                Now = DateTime.UtcNow
            });

    private sealed class UserRow
    {
        public long Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string SecurityStamp { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsLockedOut { get; set; }
        public DateTime? LockedOutUntil { get; set; }
        public int FailedLoginCount { get; set; }
        public bool MustChangePassword { get; set; }
        public bool MfaEnabled { get; set; }
        public string? MfaSecretProtected { get; set; }
        public string Language { get; set; } = "en";
        public string Theme { get; set; } = "system";
    }

    private sealed class RefreshTokenRow
    {
        public long Id { get; set; }
        public string TokenHash { get; set; } = string.Empty;
        public string FamilyId { get; set; } = string.Empty;
        public string SessionId { get; set; } = string.Empty;
        public long UserId { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
        public DateTime? RevokedAt { get; set; }
    }

    private sealed class UserSessionRow
    {
        public string SessionId { get; set; } = string.Empty;
        public string ClientType { get; set; } = string.Empty;
        public string? DeviceName { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}
