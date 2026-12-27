using Microsoft.Data.SqlClient;

namespace ReelManager.Contracts.Database;

public interface IDbConnectionFactory
{
    string ConnectionString { get; }
    bool IsConfigured { get; }
    Task<SqlConnection> OpenConnectionAsync(CancellationToken ct = default);
    Task<SqlConnection> OpenConnectionAsync(string connectionString, CancellationToken ct = default);
    void Reconfigure(string connectionString);
}

public interface IDbTransactionScope : IAsyncDisposable
{
    SqlConnection Connection { get; }
    SqlTransaction Transaction { get; }
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

public interface ITransactionManager
{
    Task<IDbTransactionScope> BeginAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted, CancellationToken ct = default);
}

public interface IDatabaseSchemaManager
{
    Task<DatabaseTestResult> TestConnectionAsync(string connectionString, CancellationToken ct = default);
    Task<SchemaApplyResult> ApplyInstallScriptsAsync(string connectionString, CancellationToken ct = default);
    Task<SchemaApplyResult> ApplyUpdateScriptsAsync(string connectionString, CancellationToken ct = default);
    Task<SchemaApplyResult> ValidateScriptsAsync(CancellationToken ct = default);
    Task<SchemaStatusResult> GetSchemaStatusAsync(CancellationToken ct = default);
}

public sealed record DatabaseTestResult(
    bool Success,
    string? ServerVersion,
    string? ServerEdition,
    int? CompatibilityLevel,
    string? DatabaseName,
    bool HasExistingTables,
    bool IsReelManagerInstalled,
    bool IsLegacyReelManager,
    string? ErrorMessage);

public sealed record ScriptExecutionRecord(
    string ScriptName,
    string Checksum,
    bool Applied,
    bool Skipped,
    long DurationMs,
    string? Error);

public sealed record SchemaApplyResult(
    bool Success,
    IReadOnlyList<ScriptExecutionRecord> Scripts,
    string? ErrorMessage);

public sealed record SchemaStatusResult(
    bool IsConfigured,
    bool IsInstalled,
    string? DatabaseName,
    string? ServerVersion,
    string? ServerEdition,
    int? CompatibilityLevel,
    string? CurrentVersion,
    int AppliedScriptCount,
    IReadOnlyList<DatabaseVersionEntry> AppliedScripts);

public sealed class DatabaseVersionEntry
{
    public long Id { get; set; }
    public string ScriptName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Checksum { get; set; } = string.Empty;
    public DateTime AppliedAt { get; set; }
    public string Status { get; set; } = string.Empty;
}
