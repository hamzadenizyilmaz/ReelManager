namespace ReelManager.Options;

public sealed class BarcodeOptions
{
    public const string Section = "Barcode";
    public string DefaultFormat { get; set; } = "Code128";
}

public sealed class LabelOptions
{
    public const string Section = "Labels";
    public int DefaultWidthMm { get; set; } = 50;
    public int DefaultHeightMm { get; set; } = 25;
    public int DefaultDpi { get; set; } = 203;
}

public sealed class ReportingOptions
{
    public const string Section = "Reporting";
    public int DefaultPageSize { get; set; } = 50;
    public int MaximumExportRows { get; set; } = 100_000;
}

public sealed class ImportOptions
{
    public const string Section = "Import";
    public int MaximumRows { get; set; } = 100_000;
    public bool EnableDuplicateDetection { get; set; } = true;
}

public sealed class ExportOptions
{
    public const string Section = "Export";
    public bool EnableCsv { get; set; } = true;
    public bool EnableExcel { get; set; } = true;
    public bool EnablePdf { get; set; } = true;
    public bool EnableJson { get; set; } = true;
}

public sealed class NotificationOptions
{
    public const string Section = "Notifications";
    public bool Enabled { get; set; } = true;
    public bool EnableEmail { get; set; }
    public bool EnableInApp { get; set; } = true;
}
