using System.Diagnostics;
using System.Runtime.InteropServices;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.Operations;

public sealed class HealthService(IDbConnectionFactory factory, IAppSettingsService settings, IDatabaseSchemaManager schema, SchemaGate schemaGate, JobMonitor jobs,
    IWebHostEnvironment env, IOptionsMonitor<BackupOptions> backup) : BaseService
{
    public async Task<ServiceResult<object>> SnapshotAsync(CancellationToken ct)
    {
        var state = await schema.GetSchemaStatusAsync(ct);
        var scripts = await schema.ValidateScriptsAsync(ct);
        var pending = scripts.Scripts.Where(s => s.Error == DAL.Schema.DatabaseSchemaManager.NotApplied).Select(s => s.ScriptName).ToList();
        await using var conn = await factory.OpenConnectionAsync(ct);
        // This page starts the update, so it must also work on the older tables. The checks below need the newer columns.
        var stats = await conn.QuerySingleAsync(new CommandDefinition(
            pending.Count > 0
            ? @"SELECT (SELECT SUM(CONVERT(BIGINT, size)) * 8192 FROM sys.database_files WHERE type = 0) AS DatabaseBytes,
                (SELECT MAX(CreatedAt) FROM BackupHistory WHERE Status = N'Completed') AS LastBackupAt,
                0 AS FailedWebhooks, 0 AS PendingWebhooks, 0 AS SecurityAlerts, 0 AS LockedAccounts, 0 AS ActiveSessions, 0 AS UnbalancedReels, 0 AS LedgerMismatches, 0 AS ReservationMismatches"
            : @"SELECT
                (SELECT SUM(CONVERT(BIGINT, size)) * 8192 FROM sys.database_files WHERE type = 0) AS DatabaseBytes,
                (SELECT MAX(CreatedAt) FROM BackupHistory WHERE Status = N'Completed') AS LastBackupAt,
                (SELECT COUNT(*) FROM WebhookDeliveries WHERE Succeeded = 0 AND NextAttemptAt IS NULL AND DeliveredAt > DATEADD(DAY, -7, SYSUTCDATETIME())) AS FailedWebhooks,
                (SELECT COUNT(*) FROM WebhookDeliveries WHERE NextAttemptAt IS NOT NULL) AS PendingWebhooks,
                (SELECT COUNT(*) FROM SecurityEvents WHERE Severity IN (N'warning', N'critical') AND CreatedAt > DATEADD(DAY, -1, SYSUTCDATETIME())) AS SecurityAlerts,
                (SELECT COUNT(*) FROM Users WHERE IsLockedOut = 1 AND LockedOutUntil > SYSUTCDATETIME()) AS LockedAccounts,
                (SELECT COUNT(*) FROM UserSessions WHERE RevokedAt IS NULL AND ExpiresAt > SYSUTCDATETIME()) AS ActiveSessions,
                (SELECT COUNT(*) FROM Reels WHERE CurrentQuantity <> CONVERT(BIGINT, AvailableQuantity) + ReservedQuantity + DamagedQuantity + QuarantineQuantity) AS UnbalancedReels,
                (SELECT COUNT(*) FROM Reels r LEFT JOIN (SELECT ReelId, SUM(CONVERT(BIGINT, Quantity)) AS Total FROM StockMovements GROUP BY ReelId) m ON m.ReelId = r.Id
                    WHERE r.CurrentQuantity <> COALESCE(m.Total, 0)) AS LedgerMismatches,
                (SELECT COUNT(*) FROM Reels r LEFT JOIN (SELECT ReelId, SUM(Quantity - ReleasedQuantity - ConsumedQuantity) AS Total FROM StockReservations
                    WHERE Status = N'Active' GROUP BY ReelId) s ON s.ReelId = r.Id WHERE r.ReservedQuantity <> COALESCE(s.Total, 0)) AS ReservationMismatches",
            commandTimeout: 60, cancellationToken: ct));
        var errors = pending.Count > 0 ? [] : await conn.QueryAsync<(string Code, int Count, DateTime LastSeen)>(new CommandDefinition(
            @"SELECT TOP (20) ErrorCode, COUNT(*), MAX(CreatedAt) FROM AuditLogs WHERE ErrorCode IS NOT NULL AND CreatedAt > DATEADD(DAY, -1, SYSUTCDATETIME())
              GROUP BY ErrorCode ORDER BY MAX(CreatedAt) DESC", cancellationToken: ct));

        var process = Process.GetCurrentProcess();
        var data = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(backup.CurrentValue.Directory, env.ContentRootPath))!);
        return Success<object>(new
        {
            Product = settings.Application.Name,
            settings.Application.Version,
            License = "AGPL-3.0",
            Runtime = RuntimeInformation.FrameworkDescription,
            Os = RuntimeInformation.OSDescription,
            Architecture = RuntimeInformation.OSArchitecture.ToString(),
            UptimeSeconds = (long)(DateTime.UtcNow - process.StartTime.ToUniversalTime()).TotalSeconds,
            MemoryBytes = process.WorkingSet64,
            DiskFreeBytes = data.AvailableFreeSpace,
            DiskTotalBytes = data.TotalSize,
            Schema = state,
            PendingScripts = pending,
            ScriptProblem = scripts.Scripts.FirstOrDefault(s => s.Error is not null and not DAL.Schema.DatabaseSchemaManager.NotApplied)?.ScriptName,
            Database = stats,
            Jobs = jobs.States,
            RecentErrors = errors.Select(e => new { e.Code, ErrorCatalog.Find(e.Code)?.Id, e.Count, e.LastSeen }).ToList()
        });
    }

    public async Task<ServiceResult<object>> ApplyMigrationsAsync(CancellationToken ct)
    {
        var result = await schema.ApplyUpdateScriptsAsync(factory.ConnectionString, ct);
        schemaGate.Recheck();
        return result.Success
            ? Success<object>(new { Applied = result.Scripts.Where(s => s.Applied).Select(s => s.ScriptName).ToList() })
            : Failure<object>("MIGRATION_FAILED", result.ErrorMessage ?? "Migration failed.", 500);
    }
}
