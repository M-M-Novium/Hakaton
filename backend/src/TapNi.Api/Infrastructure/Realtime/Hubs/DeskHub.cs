using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>
/// <c>/hubs/desk</c>: veza uživo radnika (JWT). Radnik ulazi u grupu svog šaltera; klijent ne poziva metode,
/// samo prima događaje (contracts/realtime-events.md). Terminal se na kanal uživo ne povezuje.
/// </summary>
[Authorize(Policy = AuthPolicies.Clerk)]
public sealed class DeskHub : Hub<IDeskClient>
{
    public override async Task OnConnectedAsync()
    {
        if (Context.User?.GetDeskId() is { } deskId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Desk(deskId));
        }

        await base.OnConnectedAsync();
    }
}
