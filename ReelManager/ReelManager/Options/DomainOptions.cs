namespace ReelManager.Options;

public sealed class InventoryOptions
{
    public const string Section = "Inventory";
    /// <summary>FEFO or FIFO. Applies when a stock-out request names no strategy.</summary>
    public string DefaultAllocationStrategy { get; set; } = "FEFO";
    public bool EnableLowStockNotifications { get; set; } = true;
    public bool EnableExpirationNotifications { get; set; } = true;
    public int ExpirationWarningDays { get; set; } = 30;
}

public sealed class FileUploadOptions
{
    public const string Section = "FileUpload";
    public int MaximumFileSizeMb { get; set; } = 25;
    public long MaximumFileSizeBytes => (long)Math.Clamp(MaximumFileSizeMb, 1, 500) * 1024L * 1024L;
}

public sealed class ReportingOptions
{
    public const string Section = "Reporting";
    public int MaximumExportRows { get; set; } = 100_000;
}

public sealed class WebhookOptions
{
    public const string Section = "Webhooks";
    /// <summary>Allows targets on private networks, for example an on-premises MES. File-only setting.</summary>
    public bool AllowPrivateNetworks { get; set; }
}
