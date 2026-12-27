using Microsoft.AspNetCore.SignalR;

namespace ReelManager.Infrastructure.SignalR;

/// <summary>
/// Tells open pages that stock, orders or parts changed. The message has no content; pages read the data again with their own rights.
/// Changes within one second are announced once, so an import or a busy scanner does not flood the clients.
/// </summary>
public sealed class StockAnnouncer(IHubContext<NotificationHub> hub, ILogger<StockAnnouncer> logger)
{
    private static readonly string[] Areas = ["/api/stock", "/api/reels", "/api/inventory", "/api/production", "/api/purchase-orders", "/api/goods-receipts", "/api/import", "/api/components"];
    private int _pending;

    public void Observe(HttpContext context)
    {
        var request = context.Request;
        if (context.Response.StatusCode >= 400 || HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method)) return;
        if (!Areas.Any(area => request.Path.StartsWithSegments(area)) || Interlocked.Exchange(ref _pending, 1) == 1) return;
        _ = AnnounceAsync();
    }

    private async Task AnnounceAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            Interlocked.Exchange(ref _pending, 0);
            await hub.Clients.Group(NotificationHub.InventoryGroup).SendAsync(NotificationHub.Changed);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Open pages were not told about a change"); }
    }
}
