using System.ComponentModel.DataAnnotations;

namespace ReelManager.DTOs;

public sealed record InstallerStatusDto(
    bool IsInstalled,
    bool IsLocked,
    string Version,
    string DatabaseEngine,
    bool SetupTokenRequired,
    string? SetupTokenHintPath);

public sealed record SystemRequirementItemDto(
    string Name,
    string Status,
    string CurrentValue,
    string RequiredValue,
    bool Passed);

public sealed record SystemRequirementsDto(
    bool AllPassed,
    string RuntimeVersion,
    string OperatingSystem,
    string Architecture,
    long FreeDiskSpaceMb,
    IReadOnlyList<SystemRequirementItemDto> Checks);

public sealed class DatabaseConfigRequest
{
    public string Host { get; set; } = "localhost";
    public int? Port { get; set; }
    public string? InstanceName { get; set; }
    public string Database { get; set; } = "ReelManager";
    public bool IntegratedSecurity { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool Encrypt { get; set; } = true;
    public bool TrustServerCertificate { get; set; }
    public bool CreateDatabaseIfNotExists { get; set; }
    public int ConnectionTimeoutSeconds { get; set; } = 15;
    public string? SetupToken { get; set; }
}

public sealed class InstallExecuteRequest
{
    public string? SetupToken { get; set; }
    public bool AcceptedLicense { get; set; }
    [Required] public DatabaseConfigRequest Database { get; set; } = new();
    [Required] public string ApplicationName { get; set; } = "ReelManager";
    [Required] public string PublicUrl { get; set; } = "http://localhost:5080";
    public string DefaultLanguage { get; set; } = "en";
    public string DefaultTimeZone { get; set; } = "UTC";
    public string DefaultCurrency { get; set; } = "USD";
    [Required] public string AdminFirstName { get; set; } = string.Empty;
    [Required] public string AdminLastName { get; set; } = string.Empty;
    [Required, EmailAddress] public string AdminEmail { get; set; } = string.Empty;
    [Required] public string AdminUsername { get; set; } = string.Empty;
    [Required, MinLength(10)] public string AdminPassword { get; set; } = string.Empty;
}

public sealed record InstallResultDto(
    bool Installed,
    string Version,
    string DatabaseName,
    string? ServerVersion,
    string? ServerEdition,
    int ScriptsApplied,
    long AdminUserId,
    string AdminEmail,
    DateTime CompletedAtUtc);
