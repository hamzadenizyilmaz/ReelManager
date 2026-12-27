using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using ReelManager.Contracts.Database;
using ReelManager.Services.Dashboard;

namespace ReelManager.Services.Backup;

/// <summary>
/// Native Microsoft SQL Server Backup &amp; Restore service using BACKUP DATABASE, RESTORE VERIFYONLY,
/// RESTORE HEADERONLY, RESTORE DATABASE, and DBCC CHECKDB.
/// </summary>
public sealed class BackupService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly MaintenanceGate _gate;
    private readonly IWebHostEnvironment _env;
    private readonly IOptionsMonitor<BackupOptions> _backupOptions;
    private readonly IDatabaseSchemaManager _schema;
    private readonly ILogger<BackupService> _logger;
    private readonly IMemoryCache _cache;

    public BackupService(
        IDbConnectionFactory dbFactory,
        MaintenanceGate gate,
        IWebHostEnvironment env,
        IOptionsMonitor<BackupOptions> backupOptions,
        IDatabaseSchemaManager schema,
        ILogger<BackupService> logger,
        IMemoryCache cache)
    {
        _cache = cache;
        _schema = schema;
        _logger = logger;
        _dbFactory = dbFactory;
        _gate = gate;
        _env = env;
        _backupOptions = backupOptions;
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListBackupsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(new CommandDefinition(
            "SELECT Id AS id, BackupName AS backupName, BackupType AS backupType, FileSizeBytes AS fileSizeBytes, Sha256Checksum AS sha256Checksum, IsEncrypted AS isEncrypted, Status AS status, CreatedBy AS createdBy, CreatedAt AS createdAt FROM dbo.BackupHistory ORDER BY CreatedAt DESC",
            cancellationToken: ct))).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateBackupAsync(long? userId, CancellationToken ct, string type = "Full")
    {
        var opts = _backupOptions.CurrentValue;
        var backupDir = ResolveBackupDir(opts);
        Directory.CreateDirectory(backupDir);

        var csb = new SqlConnectionStringBuilder(_dbFactory.ConnectionString);
        var dbName = csb.InitialCatalog;
        if (string.IsNullOrWhiteSpace(dbName))
            return Failure<object>("INVALID_DATABASE", "Active SQL Server connection string does not specify a database name.", 400);

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
        var backupName = $"reelmanager-{stamp}-{Guid.NewGuid():N}.bak";
        var bakPath = Path.Combine(backupDir, backupName);

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);

        // Native SQL Server COPY_ONLY + CHECKSUM backup (does not disrupt differential backup chains)
        var escapedDb = dbName.Replace("]", "]]");
        var backupSql = $"BACKUP DATABASE [{escapedDb}] TO DISK = @Path WITH COPY_ONLY, CHECKSUM, INIT, FORMAT, NAME = @BackupLabel;";
        try
        {
            await conn.ExecuteAsync(new CommandDefinition(
                backupSql,
                new { Path = bakPath, BackupLabel = $"ReelManager {type} Backup {stamp}" },
                commandTimeout: 3600,
                cancellationToken: ct));

            // Verify the created SQL Server backup set immediately via RESTORE VERIFYONLY
            await conn.ExecuteAsync(new CommandDefinition(
                "RESTORE VERIFYONLY FROM DISK = @Path WITH CHECKSUM;",
                new { Path = bakPath },
                commandTimeout: 18000,
                cancellationToken: ct));
        }
        catch (SqlException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "BACKUP_FAILED {BackupName}", backupName);
            TryDelete(bakPath);
            return Failure<object>("BACKUP_FAILED", "SQL Server rejected the backup.", 500);
        }

        var (id, fileSize, checksum) = await RegisterAsync(conn, backupName, bakPath, type, userId, ct);

        return Created<object>(new
        {
            Id = id,
            BackupName = backupName,
            DatabaseName = dbName,
            FileSizeBytes = fileSize,
            Sha256Checksum = checksum,
            VerifiedWithRestoreVerifyOnly = true
        }, "SQL Server backup created and verified.");
    }

    private static async Task<(long Id, long Size, string Checksum)> RegisterAsync(SqlConnection conn, string name, string path, string type, long? userId, CancellationToken ct)
    {
        long size = 0;
        var checksum = "REMOTE_SQL_SERVER_VERIFIED";
        if (File.Exists(path))
        {
            size = new FileInfo(path).Length;
            await using var fs = File.OpenRead(path);
            checksum = Convert.ToHexString(await global::System.Security.Cryptography.SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
        }
        var id = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
            @"INSERT INTO dbo.BackupHistory (BackupName, BackupType, FilePath, FileSizeBytes, Sha256Checksum, IsEncrypted, Status, CreatedBy, CreatedAt)
              OUTPUT INSERTED.Id VALUES (@name, @type, @path, @size, @checksum, 0, N'Completed', @userId, SYSUTCDATETIME())",
            new { name, type, path, size, checksum, userId }, cancellationToken: ct));
        return (id, size, checksum);
    }

    public async Task<ServiceResult> DeleteBackupAsync(long backupId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(string BackupName, string FilePath)?>(new CommandDefinition(
            "SELECT BackupName, FilePath FROM dbo.BackupHistory WHERE Id = @backupId", new { backupId }, cancellationToken: ct));
        if (row is null) return Failure("NOT_FOUND", "Backup record not found.", 404);
        if (!IsBackupPath(row.Value.BackupName, row.Value.FilePath)) return Failure("RESTORE_TARGET", "Invalid backup path.", 422);
        File.Delete(row.Value.FilePath);
        await conn.ExecuteAsync("DELETE FROM dbo.BackupHistory WHERE Id = @backupId", new { backupId });
        return Success("Backup deleted.");
    }

    /// <summary>Removes scheduled backups past their retention. The newest one always stays, manual backups are never touched.</summary>
    public async Task ApplyRetentionAsync(int days, CancellationToken ct)
    {
        List<long> expired;
        await using (var conn = await _dbFactory.OpenConnectionAsync(ct))
            expired = (await conn.QueryAsync<long>(new CommandDefinition(
                @"SELECT Id FROM dbo.BackupHistory WHERE BackupType = N'Scheduled' AND CreatedAt < DATEADD(DAY, -@days, SYSUTCDATETIME())
                  AND Id <> (SELECT MAX(Id) FROM dbo.BackupHistory WHERE BackupType = N'Scheduled')", new { days }, cancellationToken: ct))).ToList();
        foreach (var id in expired) await DeleteBackupAsync(id, ct);
    }

    private void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _logger.LogWarning(ex, "Partial backup file could not be removed."); }
    }

    public async Task<ServiceResult<object>> VerifyBackupAsync(long backupId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(string BackupName, string FilePath, string Sha256Checksum)?>(
            new CommandDefinition("SELECT BackupName, FilePath, Sha256Checksum FROM dbo.BackupHistory WHERE Id = @Id", new { Id = backupId }, cancellationToken: ct));
        if (row is null)
            return Failure<object>("NOT_FOUND", "Backup record not found.", 404);

        if (!IsBackupPath(row.Value.BackupName, row.Value.FilePath))
            return Failure<object>("RESTORE_TARGET", "Invalid backup path.", 422);
        var shaVerified = false;
        if (row.Value.Sha256Checksum != "REMOTE_SQL_SERVER_VERIFIED" && !File.Exists(row.Value.FilePath))
            return Failure<object>("NOT_FOUND", "Backup file missing.", 404);
        if (row.Value.Sha256Checksum != "REMOTE_SQL_SERVER_VERIFIED")
        {
            await using var fs = File.OpenRead(row.Value.FilePath);
            using var sha = global::System.Security.Cryptography.SHA256.Create();
            var actualHash = Convert.ToHexString(await sha.ComputeHashAsync(fs, ct)).ToLowerInvariant();
            if (!string.Equals(actualHash, row.Value.Sha256Checksum, StringComparison.OrdinalIgnoreCase))
                return Failure<object>("CHECKSUM_MISMATCH", "Backup .bak file failed SHA-256 verification.", 422);
            shaVerified = true;
        }

        await conn.ExecuteAsync(new CommandDefinition(
            "RESTORE VERIFYONLY FROM DISK = @Path WITH CHECKSUM;",
            new { Path = row.Value.FilePath },
            commandTimeout: 1800,
            cancellationToken: ct));

        var headers = (await conn.QueryAsync(new CommandDefinition(
            "RESTORE HEADERONLY FROM DISK = @Path;",
            new { Path = row.Value.FilePath },
            commandTimeout: 60,
            cancellationToken: ct))).ToList();

        var fileList = (await conn.QueryAsync(new CommandDefinition(
            "RESTORE FILELISTONLY FROM DISK = @Path;",
            new { Path = row.Value.FilePath },
            commandTimeout: 60,
            cancellationToken: ct))).ToList();

        return Success<object>(new
        {
            BackupName = row.Value.BackupName,
            Sha256Verified = shaVerified,
            RestoreVerifyOnlyPassed = true,
            HeaderCount = headers.Count,
            LogicalFileCount = fileList.Count
        }, "SQL Server backup verified.");
    }

    public async Task<bool> ConfirmOperatorAsync(long operatorId, string password, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(password) || password.Length > 1024) return false;
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var hash = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT PasswordHash FROM dbo.Users WHERE Id=@operatorId AND IsActive=1",
            new { operatorId }, cancellationToken: ct));
        return hash != null && SecurityHelper.VerifyPassword(password, hash).Item1;
    }

    public async Task<ServiceResult<object>> ValidateAndRestoreBackupAsync(long backupId, CancellationToken ct)
    {
        string backupName;
        string bakPath;
        string expectedHash;

        await using (var conn = await _dbFactory.OpenConnectionAsync(ct))
        {
            var row = await conn.QuerySingleOrDefaultAsync<(string BackupName, string FilePath, string Sha256Checksum)?>(
                new CommandDefinition("SELECT BackupName, FilePath, Sha256Checksum FROM dbo.BackupHistory WHERE Id = @Id", new { Id = backupId }, cancellationToken: ct));
            if (row is null)
                return Failure<object>("NOT_FOUND", "Backup record not found.", 404);

            backupName = row.Value.BackupName;
            bakPath = row.Value.FilePath;
            expectedHash = row.Value.Sha256Checksum;
            if (!IsBackupPath(backupName, bakPath))
                return Failure<object>("RESTORE_TARGET", "Invalid backup path.", 422);

            var family = await conn.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT family_guid FROM sys.database_recovery_status WHERE database_id = DB_ID() AND database_id > 4",
                cancellationToken: ct));
            if (family is null)
                return Failure<object>("RESTORE_TARGET", "Database not eligible for restore.", 422);

            if (expectedHash != "REMOTE_SQL_SERVER_VERIFIED" && !File.Exists(bakPath))
                return Failure<object>("NOT_FOUND", "Backup file missing.", 404);
            if (expectedHash != "REMOTE_SQL_SERVER_VERIFIED")
            {
                await using var fs = File.OpenRead(bakPath);
                using var sha = global::System.Security.Cryptography.SHA256.Create();
                var actualHash = Convert.ToHexString(await sha.ComputeHashAsync(fs, ct)).ToLowerInvariant();
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    return Failure<object>("CHECKSUM_MISMATCH", "Backup .bak file failed SHA-256 verification.", 422);
            }

            var headers = (await conn.QueryAsync(new CommandDefinition(
                "RESTORE HEADERONLY FROM DISK = @Path;", new { Path = bakPath }, cancellationToken: ct))).ToList();
            if (headers.Count != 1 || (Guid?)headers[0].FamilyGUID != family ||
                !string.Equals((string)headers[0].DatabaseName, conn.Database, StringComparison.OrdinalIgnoreCase) ||
                (int)headers[0].BackupType != 1 || !(bool)headers[0].HasBackupChecksums)
                return Failure<object>("RESTORE_TARGET", "Backup does not match this database.", 422);

            // Pre-restore verification
            await conn.ExecuteAsync(new CommandDefinition(
                "RESTORE VERIFYONLY FROM DISK = @Path WITH CHECKSUM;",
                new { Path = bakPath },
                commandTimeout: 1800,
                cancellationToken: ct));
        }

        var csb = new SqlConnectionStringBuilder(_dbFactory.ConnectionString);
        var dbName = csb.InitialCatalog;
        var escapedDb = dbName.Replace("]", "]]");

        // Pre-restore safety backup
        var safetyName = $"reelmanager-prerestore-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak";
        var safetyPath = Path.Combine(ResolveBackupDir(_backupOptions.CurrentValue), safetyName);

        var masterCsb = new SqlConnectionStringBuilder(_dbFactory.ConnectionString) { InitialCatalog = "master", Pooling = false };
        SqlConnection.ClearAllPools();

        long restoredComponents;
        long restoredReels;
        try
        {
            await using (var masterConn = new SqlConnection(masterCsb.ConnectionString))
            {
                await masterConn.OpenAsync(ct);

                await masterConn.ExecuteAsync(new CommandDefinition(
                    $"BACKUP DATABASE [{escapedDb}] TO DISK = @SafetyPath WITH COPY_ONLY, CHECKSUM, INIT;",
                    new { SafetyPath = safetyPath },
                    commandTimeout: 3600,
                    cancellationToken: ct));

                await masterConn.ExecuteAsync(new CommandDefinition(
                    "RESTORE VERIFYONLY FROM DISK = @SafetyPath WITH CHECKSUM;",
                    new { SafetyPath = safetyPath }, commandTimeout: 1800, cancellationToken: ct));

                ct.ThrowIfCancellationRequested();
                ct = CancellationToken.None;
                _gate.RequireRecovery(true);
                try
                {
                    await masterConn.ExecuteAsync(new CommandDefinition(
                        $"ALTER DATABASE [{escapedDb}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;",
                        commandTimeout: 60,
                        cancellationToken: ct));

                    await masterConn.ExecuteAsync(new CommandDefinition(
                        $"RESTORE DATABASE [{escapedDb}] FROM DISK = @Path WITH REPLACE, CHECKSUM, RECOVERY;",
                        new { Path = bakPath },
                        commandTimeout: 3600,
                        cancellationToken: ct));
                }
                finally
                {
                    await masterConn.ExecuteAsync(new CommandDefinition(
                        $"ALTER DATABASE [{escapedDb}] SET MULTI_USER;",
                        commandTimeout: 60,
                        cancellationToken: CancellationToken.None));
                }
            }

            SqlConnection.ClearAllPools();
            _cache.Remove(DashboardService.MonthsKey);

            // Post-restore integrity verification (DBCC CHECKDB + row counts)
            await using (var verifyConn = await _dbFactory.OpenConnectionAsync(ct))
            {
                await verifyConn.ExecuteAsync(new CommandDefinition(
                    @"SET XACT_ABORT ON;
                      BEGIN TRANSACTION;
                      UPDATE dbo.UserSessions SET RevokedAt=SYSUTCDATETIME() WHERE RevokedAt IS NULL;
                      UPDATE dbo.RefreshTokens SET RevokedAt=SYSUTCDATETIME() WHERE RevokedAt IS NULL;
                      UPDATE dbo.ApiKeys SET IsActive=0 WHERE IsActive=1;
                      UPDATE dbo.Users SET SecurityStamp=CONVERT(nvarchar(36),NEWID());
                      IF OBJECT_ID('dbo.PasswordResetTokens','U') IS NOT NULL
                          EXEC(N'DELETE FROM dbo.PasswordResetTokens');
                      COMMIT;", cancellationToken: ct));
                // The restored copy does not know its own archive or the safety copy taken a moment ago.
                foreach (var (name, path, kind) in new[] { (backupName, bakPath, "Full"), (safetyName, safetyPath, "PreRestore") })
                    if (await verifyConn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.BackupHistory WHERE BackupName = @name", new { name }) == 0)
                        await RegisterAsync(verifyConn, name, path, kind, null, ct);
                await verifyConn.ExecuteAsync(new CommandDefinition(
                    $"DBCC CHECKDB ([{escapedDb}]) WITH NO_INFOMSGS;",
                    commandTimeout: 1800,
                    cancellationToken: ct));

                restoredComponents = await verifyConn.ExecuteScalarAsync<long>(
                    new CommandDefinition("SELECT COUNT(1) FROM dbo.Components", cancellationToken: ct));
                restoredReels = await verifyConn.ExecuteScalarAsync<long>(
                    new CommandDefinition("SELECT COUNT(1) FROM dbo.Reels", cancellationToken: ct));
            }
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException or IOException)
        {
            _logger.LogError(ex, "RESTORE_FAILED {BackupName}. Safety backup {SafetyName}", backupName, safetyName);
            return Failure<object>("RESTORE_FAILED", "Restore did not finish.", 500);
        }

        // A backup from an earlier release needs the scripts this version relies on.
        var upgrade = await _schema.ApplyUpdateScriptsAsync(_dbFactory.ConnectionString, ct);
        if (!upgrade.Success)
        {
            _logger.LogError("MIGRATION_FAILED after restore: {Error}", upgrade.ErrorMessage);
            return Failure<object>("MIGRATION_FAILED", "Restored database could not be updated.", 500);
        }
        _gate.RequireRecovery(false);
        return Success<object>(new
        {
            RestoredFrom = backupName,
            DatabaseName = dbName,
            Sha256Verified = expectedHash != "REMOTE_SQL_SERVER_VERIFIED",
            DbccCheckDbPassed = true,
            PreRestoreSafetyBackup = safetyName,
            RestoredComponents = restoredComponents,
            RestoredReels = restoredReels,
            RestoredAtUtc = DateTime.UtcNow
        }, "SQL Server database restored and verified via DBCC CHECKDB.");
    }

    public async Task<ServiceResult<(FileStream Stream, string FileName)>> GetBackupFileAsync(long backupId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(string BackupName, string FilePath, string Sha256Checksum)?>(
            new CommandDefinition("SELECT BackupName, FilePath, Sha256Checksum FROM dbo.BackupHistory WHERE Id = @Id", new { Id = backupId }, cancellationToken: ct));
        if (row is null || !IsBackupPath(row.Value.BackupName, row.Value.FilePath) || !File.Exists(row.Value.FilePath))
            return Failure<(FileStream, string)>("NOT_FOUND", "Backup file not found on local application host.", 404);

        var stream = File.OpenRead(row.Value.FilePath);
        try
        {
            var actual = await global::System.Security.Cryptography.SHA256.HashDataAsync(stream, ct);
            if (!string.Equals(Convert.ToHexString(actual), row.Value.Sha256Checksum, StringComparison.OrdinalIgnoreCase))
            {
                await stream.DisposeAsync();
                return Failure<(FileStream, string)>("CHECKSUM_MISMATCH", "File digest mismatch.", 422);
            }
            stream.Position = 0;
            return Success((stream, row.Value.BackupName));
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }
    }

    private bool IsBackupPath(string name, string path)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name ||
            !name.StartsWith("reelmanager-", StringComparison.OrdinalIgnoreCase) ||
            !name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) return false;
        var expected = Path.GetFullPath(Path.Combine(ResolveBackupDir(_backupOptions.CurrentValue), name));
        return Path.IsPathFullyQualified(path) && string.Equals(expected, Path.GetFullPath(path), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
               && (!File.Exists(path) || !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint));
    }

    private string ResolveBackupDir(BackupOptions opts) =>
        Path.GetFullPath(opts.Directory, _env.ContentRootPath);
}
