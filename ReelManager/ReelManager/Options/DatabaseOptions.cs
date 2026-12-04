namespace ReelManager.Options;

public sealed class DatabaseOptions
{
    public const string Section = "Database";
    public int CommandTimeout { get; set; } = 30;
    public int ConnectionTimeout { get; set; } = 15;
    public bool EnablePooling { get; set; } = true;
    public int MaxPoolSize { get; set; } = 100;
    public bool EnableRetry { get; set; } = true;
    public int MaxRetryCount { get; set; } = 3;
    public int RetryDelayMilliseconds { get; set; } = 1000;
}
