namespace ReelManager.Options;

public sealed class ApplicationOptions
{
    public const string Section = "Application";
    public string Name { get; set; } = "ReelManager";
    /// <summary>From the program file. A settings file kept from an earlier release must not decide which version is reported.</summary>
    public static readonly string Current = typeof(ApplicationOptions).Assembly.GetName().Version!.ToString(3);
    public string Version => Current;
    public string BaseUrl { get; set; } = "http://localhost:5080";
    public string DefaultLanguage { get; set; } = "en";
    public string DefaultCurrency { get; set; } = "USD";
    public string TimeZone { get; set; } = "UTC";
    public string DataDirectory { get; set; } = "data";
    public string SetupTokenFile { get; set; } = "keys/setup.token";
}
