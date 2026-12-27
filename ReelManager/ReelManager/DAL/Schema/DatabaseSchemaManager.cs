using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Database;

namespace ReelManager.DAL.Schema;

/// <summary>
/// Manages Microsoft SQL Server schema installation, versioned T-SQL updates, and connection diagnostics.
/// Uses SQL Server sp_getapplock to guarantee single-writer schema migration safety.
/// </summary>
public sealed partial class DatabaseSchemaManager : IDatabaseSchemaManager
{
    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GoBatchRegex();

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly string _scriptsRoot;
    private readonly ILogger<DatabaseSchemaManager> _logger;

    public DatabaseSchemaManager(
        IDbConnectionFactory connectionFactory,
        IWebHostEnvironment env,
        ILogger<DatabaseSchemaManager> logger)
    {
        _connectionFactory = connectionFactory;
        var rootCandidate = Path.Combine(env.ContentRootPath, "DAL", "Scripts");
        _scriptsRoot = Directory.Exists(rootCandidate)
            ? rootCandidate
            : Path.Combine(AppContext.BaseDirectory, "DAL", "Scripts");
        _logger = logger;
    }

    public async Task<DatabaseTestResult> TestConnectionAsync(string connectionString, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await _connectionFactory.OpenConnectionAsync(connectionString, ct);
            var info = await conn.QuerySingleAsync<(string ServerVersion, string ServerEdition, int CompatibilityLevel, string DatabaseName)>(
                new CommandDefinition(
                    @"SELECT
                        CAST(@@VERSION AS NVARCHAR(500)) AS ServerVersion,
                        CAST(SERVERPROPERTY('Edition') AS NVARCHAR(200)) AS ServerEdition,
                        CAST(compatibility_level AS INT) AS CompatibilityLevel,
                        DB_NAME() AS DatabaseName
                      FROM sys.databases
                      WHERE name = DB_NAME();",
                    cancellationToken: ct));

            var tables = await GetExistingTableNamesAsync(conn, ct);
            var hasExisting = tables.Count > 0;
            var isInstalled = tables.Contains("DatabaseVersions", StringComparer.OrdinalIgnoreCase) &&
                              tables.Contains("Users", StringComparer.OrdinalIgnoreCase);
            var isLegacy = !isInstalled &&
                           tables.Contains("_prisma_migrations", StringComparer.OrdinalIgnoreCase) &&
                           tables.Contains("components", StringComparer.OrdinalIgnoreCase);

            return new DatabaseTestResult(
                Success: true,
                ServerVersion: info.ServerVersion?.Split('\n')[0].Trim(),
                ServerEdition: info.ServerEdition?.Trim(),
                CompatibilityLevel: info.CompatibilityLevel,
                DatabaseName: info.DatabaseName,
                HasExistingTables: hasExisting,
                IsReelManagerInstalled: isInstalled,
                IsLegacyReelManager: isLegacy,
                ErrorMessage: null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Microsoft SQL Server connection test failed.");
            return new DatabaseTestResult(false, null, null, null, null, false, false, false, "SQL Server connection failed.");
        }
    }

    public async Task<SchemaApplyResult> ApplyInstallScriptsAsync(string connectionString, CancellationToken ct = default)
    {
        var install = await ApplyDirectoryScriptsAsync(connectionString, Path.Combine(_scriptsRoot, "Install"), ct);
        if (!install.Success) return install;
        var updates = await ApplyUpdateScriptsAsync(connectionString, ct);
        return new SchemaApplyResult(updates.Success, install.Scripts.Concat(updates.Scripts).ToList(), updates.ErrorMessage);
    }

    public Task<SchemaApplyResult> ApplyUpdateScriptsAsync(string connectionString, CancellationToken ct = default) =>
        ApplyDirectoryScriptsAsync(connectionString, Path.Combine(_scriptsRoot, "Updates"), ct);

    private async Task<SchemaApplyResult> ApplyDirectoryScriptsAsync(string connectionString, string directoryPath, CancellationToken ct)
    {
        if (!Directory.Exists(directoryPath))
        {
            return new SchemaApplyResult(false, Array.Empty<ScriptExecutionRecord>(), "Required migration scripts are missing.");
        }

        var files = Directory.GetFiles(directoryPath, "*.sql")
            .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal)
            .ToList();

        if (files.Count == 0)
        {
            return new SchemaApplyResult(false, Array.Empty<ScriptExecutionRecord>(), "Required migration scripts are missing.");
        }

        var records = new List<ScriptExecutionRecord>();
        await using var conn = await _connectionFactory.OpenConnectionAsync(ct: ct, connectionString: connectionString);

        // Acquire SQL Server session-scoped application lock to prevent concurrent schema migrations
        var lockResult = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition(
                @"DECLARE @res INT;
                  EXEC @res = sp_getapplock @Resource = N'ReelManager_SchemaMigration', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 30000;
                  SELECT @res;",
                commandTimeout: 60, cancellationToken: ct));

        if (lockResult < 0)
        {
            return new SchemaApplyResult(false, records, $"Unable to acquire SQL Server schema migration lock (sp_getapplock code {lockResult}).");
        }

        try
        {
            var existingTables = await GetExistingTableNamesAsync(conn, ct);
            var appliedChecksums = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (existingTables.Contains("DatabaseVersions", StringComparer.OrdinalIgnoreCase))
            {
                var rows = await conn.QueryAsync<(string ScriptName, string Checksum)>(
                    new CommandDefinition("SELECT ScriptName, Checksum FROM dbo.DatabaseVersions WHERE Status = N'Applied'", cancellationToken: ct));
                foreach (var r in rows)
                    appliedChecksums[r.ScriptName] = r.Checksum;
            }

            foreach (var file in files)
            {
                var scriptName = Path.GetFileName(file);
                var sql = await File.ReadAllTextAsync(file, ct);
                var checksum = SecurityHelper.Sha256Hex(sql);

                if (appliedChecksums.TryGetValue(scriptName, out var existingChecksum))
                {
                    if (!MatchesScript(sql, existingChecksum))
                        return new SchemaApplyResult(false, records, $"Applied migration checksum mismatch: {scriptName}.");
                    records.Add(new ScriptExecutionRecord(scriptName, checksum, false, true, 0, null));
                    continue;
                }

                var sw = Stopwatch.StartNew();
                try
                {
                    await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

                    var batches = GoBatchRegex().Split(sql);
                    foreach (var batch in batches)
                    {
                        var trimmed = batch.Trim();
                        if (string.IsNullOrWhiteSpace(trimmed)) continue;
                        await conn.ExecuteAsync(new CommandDefinition(trimmed, transaction: tx, commandTimeout: 1800, cancellationToken: ct));
                    }

                    await conn.ExecuteAsync(
                        new CommandDefinition(
                            @"INSERT INTO dbo.DatabaseVersions (ScriptName, Version, Checksum, AppliedAt, Status)
                              VALUES (@ScriptName, @Version, @Checksum, @AppliedAt, N'Applied')",
                            new
                            {
                                ScriptName = scriptName,
                                Version = ApplicationOptions.Current,
                                Checksum = checksum,
                                AppliedAt = DateTime.UtcNow
                            },
                            transaction: tx,
                            cancellationToken: ct));

                    await tx.CommitAsync(ct);
                    sw.Stop();
                    records.Add(new ScriptExecutionRecord(scriptName, checksum, true, false, sw.ElapsedMilliseconds, null));
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _logger.LogError(ex, "Failed applying T-SQL script {ScriptName}", scriptName);
                    records.Add(new ScriptExecutionRecord(scriptName, checksum, false, false, sw.ElapsedMilliseconds, "Migration failed."));
                    return new SchemaApplyResult(false, records, $"Script {scriptName} failed. Check server logs.");
                }
            }

            return new SchemaApplyResult(true, records, null);
        }
        finally
        {
            try
            {
                await conn.ExecuteAsync(
                    new CommandDefinition(
                        "EXEC sp_releaseapplock @Resource = N'ReelManager_SchemaMigration', @LockOwner = 'Session';",
                        cancellationToken: CancellationToken.None));
            }
            catch
            {
                // Lock automatically releases when SQL session closes
            }
        }
    }

    private static bool MatchesScript(string text, string checksum)
    {
        var lf = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        // The original install bundle used LF with a final CRLF.
        return checksum == SecurityHelper.Sha256Hex(text) ||
               (lf.EndsWith('\n') && checksum == SecurityHelper.Sha256Hex(lf[..^1] + "\r\n")) ||
               checksum == SecurityHelper.Sha256Hex(lf) ||
               checksum == SecurityHelper.Sha256Hex(lf.Replace("\n", "\r\n", StringComparison.Ordinal));
    }

    // Validation is read-only. Check in both directions, including removed and pending scripts.
    internal const string NotApplied = "Script not applied.";

    public async Task<SchemaApplyResult> ValidateScriptsAsync(CancellationToken ct = default)
    {
        var state = await GetSchemaStatusAsync(ct);
        var records = new List<ScriptExecutionRecord>();
        if (!state.IsInstalled)
            return new(false, records, "Database is unavailable or has no migration history.");
        var applied = state.AppliedScripts.ToLookup(r => r.ScriptName, StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in new[] { "Install", "Updates" })
        {
            var directory = Path.Combine(_scriptsRoot, folder);
            if (!Directory.Exists(directory) || !Directory.EnumerateFiles(directory, "*.sql").Any())
                return new(false, records, $"Missing {folder} scripts.");
            foreach (var file in Directory.EnumerateFiles(directory, "*.sql").Order(StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                var sql = await File.ReadAllTextAsync(file, ct);
                var rows = applied[name].ToList();
                var error = !names.Add(name) || rows.Count > 1 ? "Duplicate script."
                    : rows.Count == 0 || rows[0].Status != "Applied" ? NotApplied
                    : !MatchesScript(sql, rows[0].Checksum) ? "Checksum mismatch." : null;
                records.Add(new(name, SecurityHelper.Sha256Hex(sql), false, true, 0, error));
            }
        }
        foreach (var row in state.AppliedScripts.Where(r => !names.Contains(r.ScriptName)))
            records.Add(new(row.ScriptName, row.Checksum, false, true, 0, "Script file missing."));
        var invalid = records.FirstOrDefault(r => r.Error != null);
        return new(invalid == null, records, invalid == null ? null : $"{invalid.ScriptName} - {invalid.Error}");
    }

    public async Task<SchemaStatusResult> GetSchemaStatusAsync(CancellationToken ct = default)
    {
        if (!_connectionFactory.IsConfigured)
            return new SchemaStatusResult(false, false, null, null, null, null, null, 0, Array.Empty<DatabaseVersionEntry>());

        try
        {
            await using var conn = await _connectionFactory.OpenConnectionAsync(ct);
            var info = await conn.QuerySingleAsync<(string ServerVersion, string ServerEdition, int CompatibilityLevel, string DatabaseName)>(
                new CommandDefinition(
                    @"SELECT
                        CAST(@@VERSION AS NVARCHAR(500)) AS ServerVersion,
                        CAST(SERVERPROPERTY('Edition') AS NVARCHAR(200)) AS ServerEdition,
                        CAST(compatibility_level AS INT) AS CompatibilityLevel,
                        DB_NAME() AS DatabaseName
                      FROM sys.databases
                      WHERE name = DB_NAME();",
                    cancellationToken: ct));

            var tables = await GetExistingTableNamesAsync(conn, ct);
            if (!tables.Contains("DatabaseVersions", StringComparer.OrdinalIgnoreCase))
            {
                return new SchemaStatusResult(
                    true, false, info.DatabaseName, info.ServerVersion?.Split('\n')[0].Trim(),
                    info.ServerEdition?.Trim(), info.CompatibilityLevel, null, 0, Array.Empty<DatabaseVersionEntry>());
            }

            var scripts = (await conn.QueryAsync<DatabaseVersionEntry>(
                new CommandDefinition(
                    "SELECT Id, ScriptName, Version, Checksum, AppliedAt, Status FROM dbo.DatabaseVersions ORDER BY Id ASC",
                    cancellationToken: ct))).ToList();

            return new SchemaStatusResult(
                true, scripts.Count > 0, info.DatabaseName, info.ServerVersion?.Split('\n')[0].Trim(),
                info.ServerEdition?.Trim(), info.CompatibilityLevel,
                scripts.LastOrDefault()?.Version, scripts.Count, scripts);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read SQL Server schema status");
            return new SchemaStatusResult(true, false, null, null, null, null, null, 0, Array.Empty<DatabaseVersionEntry>());
        }
    }

    private static async Task<HashSet<string>> GetExistingTableNamesAsync(SqlConnection conn, CancellationToken ct)
    {
        var names = await conn.QueryAsync<string>(
            new CommandDefinition("SELECT name FROM sys.tables;", cancellationToken: ct));
        return new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }
}
