using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>
/// <c>/hubs/desk</c>: veza uživo osoblja (JWT). Službenik ulazi u grupu svog šaltera i odmah dobija
/// trenutno stanje terminala, pa WebApp ne čeka prvu promenu.
/// </summary>
[Authorize(Policy = AuthPolicies.Clerk)]
public sealed class DeskHub(TerminalConnectionTracker terminals, TimeProvider timeProvider) : Hub<IDeskClient>
{
    public override async Task OnConnectedAsync()
    {
        if (Context.User?.GetDeskId() is { } deskId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Desk(deskId));
            await Clients.Caller.TerminalStatusChanged(
                new TerminalStatusChangedEvent(deskId, terminals.IsConnected(deskId), timeProvider.GetUtcNow()));
        }

        await base.OnConnectedAsync();
    }
}
