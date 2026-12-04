using Microsoft.AspNetCore.SignalR;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.Infrastructure.SignalR;

namespace ReelManager.Infrastructure.BackgroundServices;

public sealed class MaintenanceBackgroundService : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly IAppSettingsService _settings;
    private readonly IOptionsMonitor<BackgroundServiceOptions> _options;
    private readonly ILogger<MaintenanceBackgroundService> _logger;

    public MaintenanceBackgroundService(
        IServiceProvider services,
        IAppSettingsService settings,
        IOptionsMonitor<BackgroundServiceOptions> options,
        ILogger<MaintenanceBackgroundService> logger)
    {
        _services = services;
        _settings = settings;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.CurrentValue.Enabled) return;

        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.CurrentValue.InventoryCheckIntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!_settings.IsInstalled) continue;

            try
            {
                using var scope = _services.CreateScope();
                var dbFactory = scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>();
                var hub = scope.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();

                await using var conn = await dbFactory.OpenConnectionAsync(stoppingToken);
                var now = DateTime.UtcNow;

                await conn.ExecuteAsync(new CommandDefinition(
                    "DELETE FROM RefreshTokens WHERE ExpiresAt < @Now AND RevokedAt IS NOT NULL",
                    new { Now = now }, cancellationToken: stoppingToken));

                await conn.ExecuteAsync(new CommandDefinition(
                    "UPDATE UserSessions SET RevokedAt = @Now WHERE RevokedAt IS NULL AND ExpiresAt < @Now",
                    new { Now = now }, cancellationToken: stoppingToken));

                var lowStock = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
                    "SELECT COUNT(1) FROM vw_LowStockComponents", cancellationToken: stoppingToken));

                if (lowStock > 0)
                {
                    await hub.Clients.Group("broadcast").SendAsync("InventoryAlert", new
                    {
                        Type = "LowStock",
                        Count = lowStock,
                        TimestampUtc = now
                    }, stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Background maintenance tick encountered an error");
            }
        }
    }
}
