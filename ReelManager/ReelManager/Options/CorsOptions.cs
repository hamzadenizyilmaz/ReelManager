namespace ReelManager.Options;

public sealed class CorsOptions
{
    public const string Section = "Cors";
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
}

public sealed class RateLimitOptions
{
    public const string Section = "RateLimiting";
    public bool Enabled { get; set; } = true;
    public int LoginPermitLimit { get; set; } = 15;
    public int ApiPermitLimit { get; set; } = 300;
    public int WindowSeconds { get; set; } = 60;
}

public sealed class ReverseProxyOptions
{
    public const string Section = "ReverseProxy";
    public int ForwardLimit { get; set; } = 1;
    public string[] KnownProxies { get; set; } = Array.Empty<string>();
    public string[] KnownNetworks { get; set; } = Array.Empty<string>();
}

public sealed class SwaggerOptions
{
    public const string Section = "Swagger";
    public bool Enabled { get; set; } = true;
}
