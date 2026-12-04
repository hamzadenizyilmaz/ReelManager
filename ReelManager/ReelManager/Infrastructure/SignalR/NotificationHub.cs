using Microsoft.AspNetCore.SignalR;

namespace ReelManager.Infrastructure.SignalR;

[Authorize]
public sealed class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, "broadcast");
        await base.OnConnectedAsync();
    }
}
