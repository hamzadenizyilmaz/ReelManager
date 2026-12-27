using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.DataProtection;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.Webhooks;

public static class WebhookEvents
{
    public const string ReelCreated = "reel.created", ReelSplit = "reel.split", ReelTransferred = "reel.transferred",
        StockIn = "stock.in", StockOut = "stock.out", StockAdjusted = "stock.adjusted", StockLow = "stock.low", StockExpiring = "stock.expiring",
        GoodsReceived = "goods.received", ProductionStarted = "production.started", ProductionCompleted = "production.completed",
        ProductionCancelled = "production.cancelled", Test = "webhook.test";

    public static readonly IReadOnlyList<string> All =
    [
        ReelCreated, ReelSplit, ReelTransferred, StockIn, StockOut, StockAdjusted, StockLow, StockExpiring,
        GoodsReceived, ProductionStarted, ProductionCompleted, ProductionCancelled
    ];

    /// <summary>
    /// Queues the event in the caller's transaction. A rolled-back operation never publishes, a committed one always does.
    /// </summary>
    internal static Task EnqueueAsync(IDbConnection conn, IDbTransaction? tx, string eventType, object data, long? webhookId = null) =>
        conn.ExecuteAsync(
            @"INSERT INTO WebhookDeliveries (WebhookId, EventType, PayloadJson, AttemptCount, Succeeded, DeliveredAt, CreatedAt, NextAttemptAt)
              SELECT w.Id, @eventType, @payload, 0, 0, @now, @now, @now FROM Webhooks w
              WHERE (@webhookId IS NULL AND w.IsActive = 1 AND EXISTS (
                        SELECT 1 FROM OPENJSON(w.EventsJson) j WHERE j.value = @eventType COLLATE DATABASE_DEFAULT))
                 OR w.Id = @webhookId",
            new
            {
                eventType, webhookId, now = DateTime.UtcNow,
                payload = JsonSerializer.Serialize(new { Event = eventType, OccurredAtUtc = DateTime.UtcNow, Data = data }, JsonDefaults.Web)
            }, tx);
}

public sealed class SaveWebhookRequest
{
    [Required, MaxLength(191)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(2000)] public string Url { get; set; } = string.Empty;
    public string[] Events { get; set; } = [WebhookEvents.StockLow, WebhookEvents.ReelCreated];
    public bool IsActive { get; set; } = true;
}

public sealed class WebhookService(IDbConnectionFactory factory, IDataProtectionProvider protection, IOptionsMonitor<WebhookOptions> options) : BaseService
{
    internal const string Purpose = "ReelManager.Webhook.Secret.v1";

    public async Task<ServiceResult<IReadOnlyList<object>>> ListAsync(CancellationToken ct)
    {
        await using var conn = await factory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(new CommandDefinition(
            @"SELECT w.Id, w.Name, w.Url, w.EventsJson, w.IsActive, w.CreatedAt, w.UpdatedAt,
                     CAST(CASE WHEN w.SecretProtected IS NULL THEN 0 ELSE 1 END AS BIT) AS IsSigned,
                     (SELECT COUNT(*) FROM WebhookDeliveries d WHERE d.WebhookId = w.Id AND d.Succeeded = 0 AND d.NextAttemptAt IS NULL) AS FailedCount,
                     (SELECT COUNT(*) FROM WebhookDeliveries d WHERE d.WebhookId = w.Id AND d.NextAttemptAt IS NOT NULL) AS PendingCount
              FROM Webhooks w ORDER BY w.CreatedAt DESC, w.Id DESC", cancellationToken: ct));
        return Success<IReadOnlyList<object>>(rows.ToList());
    }

    public async Task<ServiceResult<object>> CreateAsync(long userId, SaveWebhookRequest req, CancellationToken ct)
    {
        if (await CheckAsync(req, ct) is { } problem) return Failure<object>(problem.Code!, problem.Message!, problem.StatusCode);
        var secret = "whsec_" + SecurityHelper.GenerateSecureToken(32);
        await using var conn = await factory.OpenConnectionAsync(ct);
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Webhooks (Name, Url, EventsJson, IsActive, SecretProtected, CreatedBy, CreatedAt, UpdatedAt) OUTPUT INSERTED.Id
              VALUES (@Name, @Url, @Events, @IsActive, @Secret, @userId, SYSUTCDATETIME(), SYSUTCDATETIME())",
            new { Name = req.Name.Trim(), Url = req.Url.Trim(), Events = JsonSerializer.Serialize(req.Events), req.IsActive,
                Secret = protection.CreateProtector(Purpose).Protect(secret), userId });
        return Created<object>(new { Id = id, SigningSecret = secret }, "Webhook created. The signing secret is shown once.");
    }

    public async Task<ServiceResult> UpdateAsync(long id, SaveWebhookRequest req, CancellationToken ct)
    {
        if (await CheckAsync(req, ct) is { } problem) return problem;
        await using var conn = await factory.OpenConnectionAsync(ct);
        var changed = await conn.ExecuteAsync(
            @"UPDATE Webhooks SET Name = @Name, Url = @Url, EventsJson = @Events, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id;",
            new { id, Name = req.Name.Trim(), Url = req.Url.Trim(), Events = JsonSerializer.Serialize(req.Events), req.IsActive });
        return changed == 1 ? Success("Webhook updated.") : Failure("NOT_FOUND", "Webhook not found.", 404);
    }

    public async Task<ServiceResult> DeleteAsync(long id, CancellationToken ct)
    {
        await using var conn = await factory.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await conn.ExecuteAsync("DELETE FROM WebhookDeliveries WHERE WebhookId = @id", new { id }, tx);
        if (await conn.ExecuteAsync("DELETE FROM Webhooks WHERE Id = @id", new { id }, tx) != 1)
            return Failure("NOT_FOUND", "Webhook not found.", 404);
        await tx.CommitAsync(ct);
        return Success("Webhook deleted.");
    }

    public async Task<ServiceResult> TestAsync(long id, CancellationToken ct)
    {
        await using var conn = await factory.OpenConnectionAsync(ct);
        if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Webhooks WHERE Id = @id", new { id }) == 0)
            return Failure("NOT_FOUND", "Webhook not found.", 404);
        await WebhookEvents.EnqueueAsync(conn, null, WebhookEvents.Test, new { WebhookId = id }, id);
        return Success("Test event queued.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> DeliveriesAsync(long? webhookId, bool failedOnly, CancellationToken ct)
    {
        await using var conn = await factory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(new CommandDefinition(
            @"SELECT TOP (200) d.Id, d.WebhookId, w.Name AS WebhookName, d.EventType, d.ResponseStatus, d.ResponseBody, d.AttemptCount, d.Succeeded,
                     d.CreatedAt, d.DeliveredAt AS LastAttemptAt, d.NextAttemptAt
              FROM WebhookDeliveries d JOIN Webhooks w ON w.Id = d.WebhookId
              WHERE (@webhookId IS NULL OR d.WebhookId = @webhookId) AND (@failedOnly = 0 OR d.Succeeded = 0)
              ORDER BY d.Id DESC", new { webhookId, failedOnly }, cancellationToken: ct));
        return Success<IReadOnlyList<object>>(rows.ToList());
    }

    private async Task<ServiceResult?> CheckAsync(SaveWebhookRequest req, CancellationToken ct)
    {
        if (req.Events.Length == 0 || req.Events.Any(e => !WebhookEvents.All.Contains(e)))
            return Failure("WEBHOOK_EVENT", "Unknown event.", 422);
        var (safe, reason) = await SecurityHelper.ValidateExternalUrlAsync(req.Url.Trim(), options.CurrentValue.AllowPrivateNetworks, ct);
        return safe ? null : Failure("UNSAFE_WEBHOOK_URL", reason ?? "Blocked target.", 422);
    }
}
