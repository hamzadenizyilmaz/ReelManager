namespace ReelManager.Options;

public sealed class StorageOptions
{
    public const string Section = "Storage";
    public string Provider { get; set; } = "Local";
    public LocalStorageOptions Local { get; set; } = new();
    public S3StorageOptions S3 { get; set; } = new();
}

public sealed class LocalStorageOptions
{
    public string RootPath { get; set; } = "data/storage";
}

public sealed class S3StorageOptions
{
    public bool Enabled { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
}

public sealed class FileUploadOptions
{
    public const string Section = "FileUpload";
    public int MaximumFileSizeMb { get; set; } = 25;
    public string[] AllowedExtensions { get; set; } = Array.Empty<string>();
    public long MaximumFileSizeBytes => (long)Math.Clamp(MaximumFileSizeMb, 1, 500) * 1024L * 1024L;
}
