using Microsoft.AspNetCore.SignalR;

namespace ReelManager.Infrastructure.SignalR;

/// <summary>Tells browsers that something changed. Clients then read the data through the API with their own rights.</summary>
[Authorize]
public sealed class NotificationHub : Hub
{
    internal const string InventoryGroup = "inventory";
    internal const string Changed = "changed";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.HasClaim("perm", Permissions.InventoryView) == true || Context.User?.IsInRole("SuperAdmin") == true)
            await Groups.AddToGroupAsync(Context.ConnectionId, InventoryGroup);
        await base.OnConnectedAsync();
    }
}
