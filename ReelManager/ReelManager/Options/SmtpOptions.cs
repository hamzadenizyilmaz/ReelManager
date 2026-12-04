namespace ReelManager.Options;

public sealed class SmtpOptions
{
    public const string Section = "Smtp";
    public bool Enabled { get; set; }
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Encryption { get; set; } = "StartTls";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string SenderName { get; set; } = "ReelManager";
    public string SenderAddress { get; set; } = string.Empty;
}

public sealed class IntegrationOptions
{
    public const string Section = "Integrations";
    public OAuthIntegrationOption Nexar { get; set; } = new();
    public OAuthIntegrationOption DigiKey { get; set; } = new();
    public ApiKeyIntegrationOption Mouser { get; set; } = new();
    public ApiKeyIntegrationOption LCSC { get; set; } = new();
    public ApiKeyIntegrationOption Farnell { get; set; } = new();
    public ApiKeyIntegrationOption RSComponents { get; set; } = new();
}

public sealed class OAuthIntegrationOption
{
    public bool Enabled { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}

public sealed class ApiKeyIntegrationOption
{
    public bool Enabled { get; set; }
    public string ApiKey { get; set; } = string.Empty;
}
