using ReelManager.Contracts.Configuration;
using ReelManager.Services.Backup;
using ReelManager.Services.Operations;

namespace ReelManager.Infrastructure.BackgroundServices;

public sealed class MaintenanceBackgroundService(IServiceProvider services, IAppSettingsService settings, MaintenanceGate gate, SchemaGate schema,
    IOptionsMonitor<BackgroundServiceOptions> options, ILogger<MaintenanceBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.CurrentValue.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Clamp(options.CurrentValue.InventoryCheckIntervalMinutes, 1, 1440)));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (!settings.IsInstalled || !await schema.IsCurrentAsync(stoppingToken) || !gate.TryEnter()) continue;
                try
                {
                    await using var scope = services.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<MaintenanceService>().RunAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogError(ex, "JOB_FAILED maintenance"); }
                finally { gate.Exit(); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
