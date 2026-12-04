namespace ReelManager.Options;

public sealed class JwtOptions
{
    public const string Section = "Authentication:Jwt";
    public string Issuer { get; set; } = "ReelManager";
    public string Audience { get; set; } = "ReelManager.Clients";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; set; } = 20;
    public int RefreshTokenExpirationDays { get; set; } = 14;
}
