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
    public bool SlidingExpiration { get; set; } = true;
}

public sealed class MfaAuthOptions
{
    public bool Enabled { get; set; } = true;
    public string Issuer { get; set; } = "ReelManager";
}
