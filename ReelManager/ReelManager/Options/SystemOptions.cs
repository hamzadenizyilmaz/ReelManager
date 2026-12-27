namespace ReelManager.Options;

public sealed class BackupOptions
{
    public const string Section = "Backup";
    public string Directory { get; set; } = "data/backups";
    public bool ScheduledBackup { get; set; }
    public int ScheduledHourUtc { get; set; } = 2;
    public int RetentionDays { get; set; } = 30;
}

public sealed class UpdateOptions
{
    public const string Section = "Updates";
    public bool Enabled { get; set; } = true;
    public string RepositoryOwner { get; set; } = "hamzadenizyilmaz";
    public string RepositoryName { get; set; } = "ReelManager";
    public string Repository => $"{RepositoryOwner}/{RepositoryName}";
}

public sealed class BackgroundServiceOptions
{
    public const string Section = "BackgroundServices";
    public bool Enabled { get; set; } = true;
    public int InventoryCheckIntervalMinutes { get; set; } = 5;
    /// <summary>Audit and security events older than this are removed. Zero keeps them forever.</summary>
    public int AuditRetentionDays { get; set; }
}

public sealed class CliOptions
{
    public const string Section = "Cli";
    public int RequestTimeoutSeconds { get; set; } = 60;
}
