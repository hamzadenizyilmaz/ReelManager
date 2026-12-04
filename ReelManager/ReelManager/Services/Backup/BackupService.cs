using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.Backup;

/// <summary>
/// Native Microsoft SQL Server Backup &amp; Restore service using BACKUP DATABASE, RESTORE VERIFYONLY,
/// RESTORE HEADERONLY, RESTORE DATABASE, and DBCC CHECKDB.
/// </summary>
public sealed class BackupService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly IOptionsMonitor<BackupOptions> _backupOptions;

    public BackupService(
        IDbConnectionFactory dbFactory,
        IWebHostEnvironment env,
        IOptionsMonitor<BackupOptions> backupOptions)
    {
        _dbFactory = dbFactory;
        _env = env;
        _backupOptions = backupOptions;
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListBackupsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(new CommandDefinition(
            "SELECT Id, BackupName, BackupType, FileSizeBytes, Sha256Checksum, IsEncrypted, Status, CreatedBy, CreatedAt FROM dbo.BackupHistory ORDER BY CreatedAt DESC",
            cancellationToken: ct))).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateBackupAsync(long? userId, CancellationToken ct)
    {
        var opts = _backupOptions.CurrentValue;
        var backupDir = ResolveBackupDir(opts);
        Directory.CreateDirectory(backupDir);

        var csb = new SqlConnectionStringBuilder(_dbFactory.ConnectionString);
        var dbName = csb.InitialCatalog;
        if (string.IsNullOrWhiteSpace(dbName))
            return Failure<object>("INVALID_DATABASE", "Active SQL Server connection string does not specify a database name.", 400);

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
        var backupName = $"reelmanager-{dbName}-{stamp}.bak";
        var bakPath = Path.Combine(backupDir, backupName);

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);

        // Native SQL Server COPY_ONLY + CHECKSUM backup (does not disrupt differential backup chains)
        var escapedDb = dbName.Replace("]", "]]");
        var backupSql = $"BACKUP DATABASE [{escapedDb}] TO DISK = @Path WITH COPY_ONLY, CHECKSUM, INIT, FORMAT, NAME = @BackupLabel;";
        await conn.ExecuteAsync(new CommandDefinition(
            backupSql,
            new { Path = bakPath, BackupLabel = $"ReelManager Full Backup {stamp}" },
            commandTimeout: 300,
            cancellationToken: ct));

        // Verify the created SQL Server backup set immediately via RESTORE VERIFYONLY
        await conn.ExecuteAsync(new CommandDefinition(
            "RESTORE VERIFYONLY FROM DISK = @Path WITH CHECKSUM;",
            new { Path = bakPath },
            commandTimeout: 180,
            cancellationToken: ct));

        long fileSize = 0;
        string checksum = "REMOTE_SQL_SERVER_VERIFIED";
        if (File.Exists(bakPath))
        {
            var info = new FileInfo(bakPath);
            fileSize = info.Length;
            await using var fs = File.OpenRead(bakPath);
            using var sha = global::System.Security.Cryptography.SHA256.Create();
            var hash = await sha.ComputeHashAsync(fs, ct);
            checksum = Convert.ToHexString(hash).ToLowerInvariant();
        }

        var id = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
            @"INSERT INTO dbo.BackupHistory (BackupName, BackupType, FilePath, FileSizeBytes, Sha256Checksum, IsEncrypted, Status, CreatedBy, CreatedAt)
              VALUES (@Name, N'Full', @Path, @Size, @Hash, 0, N'Completed', @UserId, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Name = backupName, Path = bakPath, Size = fileSize, Hash = checksum, UserId = userId, Now = DateTime.UtcNow },
            cancellationToken: ct));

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

    public async Task<ServiceResult<object>> VerifyBackupAsync(long backupId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(string BackupName, string FilePath, string Sha256Checksum)?>(
            new CommandDefinition("SELECT BackupName, FilePath, Sha256Checksum FROM dbo.BackupHistory WHERE Id = @Id", new { Id = backupId }, cancellationToken: ct));
        if (row is null)
            return Failure<object>("NOT_FOUND", "Backup record not found.", 404);

        var shaVerified = false;
        if (File.Exists(row.Value.FilePath) && row.Value.Sha256Checksum != "REMOTE_SQL_SERVER_VERIFIED")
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
            commandTimeout: 180,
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

            if (File.Exists(bakPath) && expectedHash != "REMOTE_SQL_SERVER_VERIFIED")
            {
                await using var fs = File.OpenRead(bakPath);
                using var sha = global::System.Security.Cryptography.SHA256.Create();
                var actualHash = Convert.ToHexString(await sha.ComputeHashAsync(fs, ct)).ToLowerInvariant();
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    return Failure<object>("CHECKSUM_MISMATCH", "Backup .bak file failed SHA-256 verification.", 422);
            }

            // Pre-restore verification
            await conn.ExecuteAsync(new CommandDefinition(
                "RESTORE VERIFYONLY FROM DISK = @Path WITH CHECKSUM;",
                new { Path = bakPath },
                commandTimeout: 180,
                cancellationToken: ct));
        }

        var csb = new SqlConnectionStringBuilder(_dbFactory.ConnectionString);
        var dbName = csb.InitialCatalog;
        var escapedDb = dbName.Replace("]", "]]");

        // Pre-restore safety backup
        var safetyName = $"pre-restore-{dbName}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.bak";
        var safetyPath = Path.Combine(ResolveBackupDir(_backupOptions.CurrentValue), safetyName);

        var masterCsb = new SqlConnectionStringBuilder(_dbFactory.ConnectionString) { InitialCatalog = "master", Pooling = false };
        SqlConnection.ClearAllPools();

        await using (var masterConn = new SqlConnection(masterCsb.ConnectionString))
        {
            await masterConn.OpenAsync(ct);

            await masterConn.ExecuteAsync(new CommandDefinition(
                $"BACKUP DATABASE [{escapedDb}] TO DISK = @SafetyPath WITH COPY_ONLY, CHECKSUM, INIT;",
                new { SafetyPath = safetyPath },
                commandTimeout: 300,
                cancellationToken: ct));

            try
            {
                await masterConn.ExecuteAsync(new CommandDefinition(
                    $"ALTER DATABASE [{escapedDb}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;",
                    commandTimeout: 60,
                    cancellationToken: ct));

                await masterConn.ExecuteAsync(new CommandDefinition(
                    $"RESTORE DATABASE [{escapedDb}] FROM DISK = @Path WITH REPLACE, CHECKSUM, RECOVERY;",
                    new { Path = bakPath },
                    commandTimeout: 300,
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

        // Post-restore integrity verification (DBCC CHECKDB + row counts)
        long restoredComponents;
        long restoredReels;
        await using (var verifyConn = await _dbFactory.OpenConnectionAsync(ct))
        {
            await verifyConn.ExecuteAsync(new CommandDefinition(
                $"DBCC CHECKDB ([{escapedDb}]) WITH NO_INFOMSGS;",
                commandTimeout: 180,
                cancellationToken: ct));

            restoredComponents = await verifyConn.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.Components", cancellationToken: ct));
            restoredReels = await verifyConn.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.Reels", cancellationToken: ct));
        }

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

    public async Task<ServiceResult<(string FilePath, string FileName)>> GetBackupFileAsync(long backupId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(string BackupName, string FilePath)?>(
            new CommandDefinition("SELECT BackupName, FilePath FROM dbo.BackupHistory WHERE Id = @Id", new { Id = backupId }, cancellationToken: ct));
        if (row is null || !File.Exists(row.Value.FilePath))
            return Failure<(string, string)>("NOT_FOUND", "Backup file not found on local application host.", 404);

        return Success((row.Value.FilePath, row.Value.BackupName));
    }

    private string ResolveBackupDir(BackupOptions opts) =>
        Path.IsPathRooted(opts.Directory) ? opts.Directory : Path.Combine(_env.ContentRootPath, opts.Directory);
}
