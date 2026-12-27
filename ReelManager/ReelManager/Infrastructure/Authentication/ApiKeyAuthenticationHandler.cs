using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;

namespace ReelManager.Infrastructure.Authentication;

public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-Api-Key";

    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAppSettingsService _settings;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IDbConnectionFactory dbFactory,
        IAppSettingsService settings)
        : base(options, logger, encoder)
    {
        _dbFactory = dbFactory;
        _settings = settings;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!_settings.IsInstalled)
            return AuthenticateResult.NoResult();

        if (!Request.Headers.TryGetValue(HeaderName, out var values))
            return AuthenticateResult.NoResult();

        var rawKey = values.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(rawKey))
            return AuthenticateResult.Fail("Empty API key.");

        var keyHash = SecurityHelper.Sha256Hex(rawKey.Trim());
        await using var conn = await _dbFactory.OpenConnectionAsync();

        var record = await conn.QuerySingleOrDefaultAsync<ApiKeyLookupRow>(
            @"SELECT k.Id, k.UserId, k.ScopesJson, k.IsActive, k.ExpiresAt, u.Email, u.Username, u.IsActive AS UserActive
              FROM ApiKeys k
              INNER JOIN Users u ON u.Id = k.UserId
              WHERE k.KeyHash = @KeyHash AND u.MustChangePassword = 0",
            new { KeyHash = keyHash });

        if (record is null || !record.IsActive || !record.UserActive)
            return AuthenticateResult.Fail("Invalid or inactive API key.");

        if (record.ExpiresAt.HasValue && record.ExpiresAt.Value < DateTime.UtcNow)
            return AuthenticateResult.Fail("API key expired.");

        await conn.ExecuteAsync(
            "UPDATE ApiKeys SET LastUsedAt = @Now WHERE Id = @Id",
            new { Now = DateTime.UtcNow, record.Id });

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, record.UserId.ToString()),
            new(ClaimTypes.Email, record.Email),
            new(ClaimTypes.Name, record.Username),
            new("auth_method", "apikey")
        };

        var scopes = JsonSerializer.Deserialize<string[]>(record.ScopesJson) ?? Array.Empty<string>();
        var (roles, permissions) = await Services.Authentication.AuthService.GetUserRolesAndPermissionsAsync(conn, record.UserId);
        foreach (var scope in scopes)
        {
            if (Permissions.All.Any(p => p.Code == scope) &&
                (roles.Contains("SuperAdmin") || permissions.Contains(scope)))
                claims.Add(new Claim("perm", scope));
        }

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }

    private sealed class ApiKeyLookupRow
    {
        public long Id { get; set; }
        public long UserId { get; set; }
        public string ScopesJson { get; set; } = "[]";
        public bool IsActive { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public bool UserActive { get; set; }
    }
}
