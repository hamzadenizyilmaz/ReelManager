namespace ReelManager.Options;

public sealed class AuthenticationOptions
{
    public const string Section = "Authentication";
    public CookieAuthOptions Cookie { get; set; } = new();
    public JwtOptions Jwt { get; set; } = new();
    public MfaAuthOptions Mfa { get; set; } = new();
}

public sealed class CookieAuthOptions
{
    public string Name { get; set; } = "ReelManager.Auth";
    public int ExpirationMinutes { get; set; } = 480;
}

public sealed class MfaAuthOptions
{
    public string Issuer { get; set; } = "ReelManager";
}
