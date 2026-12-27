using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.Services.Backup;
using ReelManager.Services.Operations;

namespace ReelManager.Services.Webhooks;

/// <summary>
/// Delivers queued events. Each row is leased before sending, so several instances never send the same attempt twice.
/// The connection callback validates the resolved address, which also closes DNS rebinding.
/// </summary>
public sealed class WebhookDispatcher : BackgroundService
{
    private static readonly TimeSpan[] Backoff = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2)];
    private readonly IDbConnectionFactory _factory;
    private readonly IAppSettingsService _settings;
    private readonly MaintenanceGate _gate;
    private readonly SchemaGate _schema;
    private readonly JobMonitor _jobs;
    private readonly IDataProtector _protector;
    private readonly ILogger<WebhookDispatcher> _logger;
    private readonly HttpClient _http;

    public WebhookDispatcher(IDbConnectionFactory factory, IAppSettingsService settings, MaintenanceGate gate, SchemaGate schema, JobMonitor jobs,
        IDataProtectionProvider protection, IOptionsMonitor<WebhookOptions> options, ILogger<WebhookDispatcher> logger)
    {
        (_factory, _settings, _gate, _schema, _jobs, _logger) = (factory, settings, gate, schema, jobs, logger);
        _protector = protection.CreateProtector(WebhookService.Purpose);
        _http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseProxy = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(1),
            ConnectCallback = async (context, ct) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
                if (addresses.Length == 0 || (!options.CurrentValue.AllowPrivateNetworks && addresses.Any(SecurityHelper.IsPrivateOrReservedIp)))
                    throw new HttpRequestException("Webhook target address is not allowed.");
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch { socket.Dispose(); throw; }
            }
        }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 65536 };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (!_settings.IsInstalled || !await _schema.IsCurrentAsync(stoppingToken) || !_gate.TryEnter()) continue;
                try { while (await DeliverBatchAsync(stoppingToken) > 0) { } _jobs.Success("webhooks"); }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _jobs.Failure("webhooks");
                    _logger.LogError(ex, "JOB_FAILED webhooks");
                }
                finally { _gate.Exit(); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task<int> DeliverBatchAsync(CancellationToken ct)
    {
        List<Delivery> batch;
        await using (var conn = await _factory.OpenConnectionAsync(ct))
        {
            batch = (await conn.QueryAsync<Delivery>(new CommandDefinition(
                @"WITH due AS (
                      SELECT TOP (20) * FROM WebhookDeliveries WITH (UPDLOCK, READPAST, ROWLOCK)
                      WHERE NextAttemptAt IS NOT NULL AND NextAttemptAt <= SYSUTCDATETIME() ORDER BY NextAttemptAt, Id)
                  UPDATE due SET AttemptCount = AttemptCount + 1, DeliveredAt = SYSUTCDATETIME(), NextAttemptAt = DATEADD(MINUTE, 2, SYSUTCDATETIME())
                  OUTPUT INSERTED.Id, INSERTED.WebhookId, INSERTED.EventType, INSERTED.PayloadJson, INSERTED.AttemptCount, INSERTED.DeliveryId",
                cancellationToken: ct))).ToList();
        }
        await Parallel.ForEachAsync(batch, new ParallelOptions { MaxDegreeOfParallelism = 5, CancellationToken = ct }, async (row, token) => await SendAsync(row, token));
        return batch.Count;
    }

    private async Task SendAsync(Delivery row, CancellationToken ct)
    {
        await using var conn = await _factory.OpenConnectionAsync(ct);
        var hook = await conn.QuerySingleOrDefaultAsync<(string Url, string? Secret, bool IsActive)>(
            "SELECT Url, SecretProtected, IsActive FROM Webhooks WHERE Id = @WebhookId", new { row.WebhookId });
        int? status = null;
        string? answer;
        var delivered = false;
        if (hook.Url is null || (!hook.IsActive && row.EventType != WebhookEvents.Test)) (answer, row.AttemptCount) = ("Webhook disabled.", Backoff.Length + 1);
        else
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, hook.Url)
                { Content = new StringContent(row.PayloadJson, Encoding.UTF8, "application/json") };
                request.Headers.UserAgent.ParseAdd("ReelManager-Webhook/4.5");
                request.Headers.Add("X-ReelManager-Event", row.EventType);
                request.Headers.Add("X-ReelManager-Delivery", row.DeliveryId.ToString());
                if (hook.Secret is not null)
                    request.Headers.Add("X-ReelManager-Signature", Sign(_protector.Unprotect(hook.Secret), DateTimeOffset.UtcNow.ToUnixTimeSeconds(), row.PayloadJson));
                using var response = await _http.SendAsync(request, ct);
                status = (int)response.StatusCode;
                answer = await response.Content.ReadAsStringAsync(ct);
                delivered = response.IsSuccessStatusCode;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or SocketException or CryptographicException or IOException)
            {
                answer = ex is TaskCanceledException ? "Timeout." : ex.InnerException?.Message ?? ex.Message;
            }
        }
        DateTime? next = delivered || row.AttemptCount > Backoff.Length ? null : DateTime.UtcNow + Backoff[row.AttemptCount - 1];
        if (!delivered && next is null) _logger.LogWarning("WEBHOOK_DELIVERY {DeliveryId} {EventType} {Status}", row.DeliveryId, row.EventType, status);
        await conn.ExecuteAsync(
            @"UPDATE WebhookDeliveries SET Succeeded = @delivered, ResponseStatus = @status, ResponseBody = LEFT(@answer, 1000),
              DeliveredAt = SYSUTCDATETIME(), NextAttemptAt = @next WHERE Id = @Id", new { row.Id, delivered, status, answer, next });
    }

    /// <summary>t=unix-seconds,v1=hex(HMAC-SHA256(secret, "t.body")). Receivers reject old timestamps to stop replays.</summary>
    internal static string Sign(string secret, long timestamp, string body) =>
        $"t={timestamp},v1={Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"))).ToLowerInvariant()}";

    public override void Dispose()
    {
        _http.Dispose();
        base.Dispose();
    }

    private sealed class Delivery
    {
        public long Id { get; set; }
        public long WebhookId { get; set; }
        public string EventType { get; set; } = string.Empty;
        public string PayloadJson { get; set; } = string.Empty;
        public int AttemptCount { get; set; }
        public Guid DeliveryId { get; set; }
    }
}
