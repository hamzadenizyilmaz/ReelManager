namespace ReelManager.Options;

public sealed class ApplicationOptions
{
    public const string Section = "Application";
    public string Name { get; set; } = "ReelManager";
    public string Version { get; set; } = "1.0.0";
    public string Environment { get; set; } = "Production";
    public string BaseUrl { get; set; } = "http://localhost:5080";
    public string DefaultLanguage { get; set; } = "en";
    public string DefaultCurrency { get; set; } = "USD";
    public string TimeZone { get; set; } = "UTC";
    public string DataDirectory { get; set; } = "data";
    public string SetupTokenFile { get; set; } = "keys/setup.token";
}
