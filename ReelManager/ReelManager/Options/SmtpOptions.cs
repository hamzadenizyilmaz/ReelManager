namespace ReelManager.Options;

public sealed class SmtpOptions
{
    public const string Section = "Smtp";
    public bool Enabled { get; set; }
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string SenderName { get; set; } = "ReelManager";
    public string SenderAddress { get; set; } = string.Empty;
}
