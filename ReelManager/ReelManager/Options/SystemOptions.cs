namespace ReelManager.Options;

public sealed class BackupOptions
{
    public const string Section = "Backup";
    public bool Enabled { get; set; } = true;
    public string Directory { get; set; } = "data/backups";
    public bool ScheduledBackup { get; set; }
    public int RetentionDays { get; set; } = 30;
    public bool EnableChecksum { get; set; } = true;
}

public sealed class UpdateOptions
{
    public const string Section = "Updates";
    public bool Enabled { get; set; } = true;
    public string RepositoryOwner { get; set; } = "hamzadenizyilmaz";
    public string RepositoryName { get; set; } = "ReelManager";
    public string ReleaseChannel { get; set; } = "Stable";
    public bool RequireSignature { get; set; } = true;
    public string Repository => $"{RepositoryOwner}/{RepositoryName}";
}

public sealed class BackgroundServiceOptions
{
    public const string Section = "BackgroundServices";
    public bool Enabled { get; set; } = true;
    public int InventoryCheckIntervalMinutes { get; set; } = 5;
    public int UpdateCheckIntervalHours { get; set; } = 24;
    public int CleanupIntervalHours { get; set; } = 1;
}

public sealed class LocalizationOptions
{
    public const string Section = "Localization";
    public string DefaultCulture { get; set; } = "en";
    public string[] SupportedCultures { get; set; } = new[] { "en", "tr" };
}

public sealed class DesktopOptions
{
    public const string Section = "Desktop";
    public bool EnableLocalMode { get; set; } = true;
    public bool EnableRemoteMode { get; set; } = true;
    public string LocalHost { get; set; } = "127.0.0.1";
}

public sealed class CliOptions
{
    public const string Section = "Cli";
    public string DefaultOutput { get; set; } = "Table";
    public int RequestTimeoutSeconds { get; set; } = 60;
}

public sealed class HealthCheckOptions
{
    public const string Section = "HealthChecks";
    public bool Enabled { get; set; } = true;
    public bool EnableDatabaseCheck { get; set; } = true;
    public bool EnableStorageCheck { get; set; } = true;
}
