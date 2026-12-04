namespace ReelManager.Options;

public sealed class InstallationOptions
{
    public const string Section = "Installation";
    public bool IsInstalled { get; set; }
    public DateTime? InstalledAt { get; set; }
    public string InstalledVersion { get; set; } = "1.0.0";
}
