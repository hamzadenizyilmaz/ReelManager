namespace ReelManager.Options;

public sealed class ConnectionStringOptions
{
    public const string Section = "ConnectionStrings";
    public string ReelManager { get; set; } = string.Empty;
}
