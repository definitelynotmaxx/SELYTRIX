using Microsoft.AspNetCore.SignalR;

namespace Selytrix.Core.Realtime;

/// <summary>
/// Live updates hub. Clients connect to <c>/hubs/updates?access_token=&lt;Core token&gt;</c>.
/// Server-push events mirror the REST data (spec PART 12).
/// </summary>
public class UpdatesHub : Hub
{
    public override Task OnConnectedAsync()
    {
        // Authentication is enforced by the authorization policy on the hub mapping.
        return base.OnConnectedAsync();
    }
}
