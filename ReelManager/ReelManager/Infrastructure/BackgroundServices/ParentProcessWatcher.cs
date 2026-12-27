using System.Diagnostics;

namespace ReelManager.Infrastructure.BackgroundServices;

/// <summary>
/// Stops the local server when the desktop application that started it disappears, including after a crash.
/// </summary>
internal sealed class ParentProcessWatcher(int parentId, IHostApplicationLifetime lifetime, ILogger<ParentProcessWatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var parent = Process.GetProcessById(parentId);
            await parent.WaitForExitAsync(stoppingToken);
        }
        catch (ArgumentException) { }
        catch (OperationCanceledException) { return; }
        logger.LogWarning("Desktop process {ParentId} ended. Stopping the local server.", parentId);
        lifetime.StopApplication();
    }
}
