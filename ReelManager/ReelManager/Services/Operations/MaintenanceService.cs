using Microsoft.AspNetCore.SignalR;
using ReelManager.Contracts.Database;
using ReelManager.Infrastructure.SignalR;
using ReelManager.Services.Backup;
using ReelManager.Services.Inventory;
using ReelManager.Services.Webhooks;

namespace ReelManager.Services.Operations;

/// <summary>Recurring work. A database lock keeps several application instances from running it at the same time.</summary>
public sealed class MaintenanceService(IDbConnectionFactory factory, InventoryService inventory, BackupService backups, JobMonitor jobs,
    IHubContext<NotificationHub> hub, IOptionsMonitor<InventoryOptions> inventoryOptions, IOptionsMonitor<BackupOptions> backupOptions,
    IOptionsMonitor<BackgroundServiceOptions> options, ILogger<MaintenanceService> logger)
{
    public async Task<bool> RunAsync(CancellationToken ct)
    {
        await using var guard = await factory.OpenConnectionAsync(ct);
        if (await guard.ExecuteScalarAsync<int>(
            "DECLARE @r INT; EXEC @r = sp_getapplock N'ReelManager_Maintenance', 'Exclusive', 'Session', 0; SELECT @r") < 0) return false;
        try
        {
            await StepAsync("cleanup", () => CleanupAsync(guard, ct), ct);
            await StepAsync("reservations", async () => { await inventory.ReleaseExpiredReservationsAsync(ct); }, ct);
            await StepAsync("alerts", () => AlertsAsync(guard, ct), ct);
            await StepAsync("scheduled-backup", () => BackupAsync(guard, ct), ct);
            return true;
        }
        finally { await guard.ExecuteAsync("EXEC sp_releaseapplock N'ReelManager_Maintenance', 'Session'"); }
    }

    private async Task StepAsync(string name, Func<Task> work, CancellationToken ct)
    {
        try { await work(); jobs.Success(name); }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            jobs.Failure(name);
            logger.LogError(ex, "JOB_FAILED {Job}", name);
        }
    }

    private Task CleanupAsync(IDbConnection conn, CancellationToken ct) => conn.ExecuteAsync(new CommandDefinition(
        @"DELETE FROM RefreshTokens WHERE ExpiresAt < DATEADD(DAY, -7, SYSUTCDATETIME());
          UPDATE UserSessions SET RevokedAt = SYSUTCDATETIME() WHERE RevokedAt IS NULL AND ExpiresAt < SYSUTCDATETIME();
          DELETE FROM UserSessions WHERE RevokedAt < DATEADD(DAY, -90, SYSUTCDATETIME());
          DELETE FROM PasswordResetTokens WHERE ExpiresAt < SYSUTCDATETIME();
          DELETE FROM WebhookDeliveries WHERE NextAttemptAt IS NULL AND DeliveredAt < DATEADD(DAY, -30, SYSUTCDATETIME());
          DELETE FROM Notifications WHERE CreatedAt < DATEADD(DAY, -90, SYSUTCDATETIME());
          IF @audit > 0
          BEGIN
              DELETE TOP (20000) FROM AuditLogs WHERE CreatedAt < DATEADD(DAY, -@audit, SYSUTCDATETIME());
              DELETE TOP (20000) FROM SecurityEvents WHERE CreatedAt < DATEADD(DAY, -@audit, SYSUTCDATETIME());
          END",
        new { audit = Math.Max(0, options.CurrentValue.AuditRetentionDays) }, commandTimeout: 120, cancellationToken: ct));

    private async Task AlertsAsync(IDbConnection conn, CancellationToken ct)
    {
        var settings = inventoryOptions.CurrentValue;
        if (settings.EnableLowStockNotifications)
            await AlertAsync(conn, "LowStock", "warning", "Low stock", "{0} components are at or below their minimum stock.", "/inventory/low-stock", WebhookEvents.StockLow,
                "SELECT COUNT(*) FROM vw_LowStockComponents",
                "SELECT TOP (50) Sku, ManufacturerPartNumber, AvailableQuantity, MinimumStock FROM vw_LowStockComponents ORDER BY AvailableQuantity, Sku", null, ct);
        if (settings.EnableExpirationNotifications)
            await AlertAsync(conn, "Expiring", "danger", "Expiring stock", "{0} reels expire soon or have expired.", "/inventory/expiring", WebhookEvents.StockExpiring,
                "SELECT COUNT(*) FROM Reels WHERE Status = N'Active' AND CurrentQuantity > 0 AND ExpirationDate <= @horizon",
                "SELECT TOP (50) ReelCode, CurrentQuantity, ExpirationDate FROM Reels WHERE Status = N'Active' AND CurrentQuantity > 0 AND ExpirationDate <= @horizon ORDER BY ExpirationDate, Id",
                new { horizon = DateTime.UtcNow.Date.AddDays(Math.Clamp(settings.ExpirationWarningDays, 1, 365)) }, ct);
    }

    // Repeats only when the number changes or a day has passed.
    private async Task AlertAsync(IDbConnection conn, string type, string severity, string title, string message, string link, string webhookEvent,
        string countSql, string detailSql, object? args, CancellationToken ct)
    {
        var count = await conn.ExecuteScalarAsync<long>(new CommandDefinition(countSql, args, cancellationToken: ct));
        var last = await conn.QueryFirstOrDefaultAsync<(long? Quantity, DateTime CreatedAt)>(new CommandDefinition(
            "SELECT TOP (1) Quantity, CreatedAt FROM Notifications WHERE NotificationType = @type AND UserId IS NULL ORDER BY Id DESC", new { type }, cancellationToken: ct));
        if (count == 0 || (last.Quantity == count && last.CreatedAt > DateTime.UtcNow.AddDays(-1))) return;
        await conn.ExecuteAsync(new CommandDefinition(
            @"INSERT INTO Notifications (NotificationType, Severity, Title, Message, LinkUrl, Quantity, CreatedAt)
              VALUES (@type, @severity, @title, @message, @link, @count, SYSUTCDATETIME())",
            new { type, severity, title, message = string.Format(global::System.Globalization.CultureInfo.InvariantCulture, message, count), link, count }, cancellationToken: ct));
        var items = (await conn.QueryAsync(new CommandDefinition(detailSql, args, cancellationToken: ct))).ToList();
        await WebhookEvents.EnqueueAsync(conn, null, webhookEvent, new { Count = count, Items = items });
        await hub.Clients.Group(NotificationHub.InventoryGroup).SendAsync(NotificationHub.Changed, new { type, count }, ct);
    }

    private async Task BackupAsync(IDbConnection conn, CancellationToken ct)
    {
        var settings = backupOptions.CurrentValue;
        if (!settings.ScheduledBackup) return;
        var now = DateTime.UtcNow;
        var last = await conn.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
            "SELECT MAX(CreatedAt) FROM BackupHistory WHERE BackupType = N'Scheduled' AND Status = N'Completed'", cancellationToken: ct));
        if (now.Hour >= Math.Clamp(settings.ScheduledHourUtc, 0, 23) && (last is null || last.Value.Date < now.Date))
        {
            var result = await backups.CreateBackupAsync(null, ct, "Scheduled");
            if (!result.Succeeded) throw new InvalidOperationException(result.Code);
        }
        await backups.ApplyRetentionAsync(Math.Max(1, settings.RetentionDays), ct);
    }
}
