using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>
/// <c>/hubs/desk</c>: veza uživo osoblja (JWT). Službenik ulazi u grupu svog šaltera i odmah dobija
/// trenutno stanje terminala, pa WebApp ne čeka prvu promenu.
/// </summary>
[Authorize(Policy = AuthPolicies.Staff)]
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

/// <summary>
/// <c>/hubs/terminal</c>: veza uživo terminala (ključ šaltera). Promenu stanja terminala javlja WebApp-u
/// istog šaltera.
/// </summary>
[Authorize(Policy = AuthPolicies.Terminal)]
public sealed class TerminalHub(
    TerminalConnectionTracker terminals,
    IHubContext<DeskHub, IDeskClient> deskHub,
    TimeProvider timeProvider,
    ILogger<TerminalHub> logger) : Hub<ITerminalClient>
{
    public override async Task OnConnectedAsync()
    {
        var deskId = Context.User?.GetDeskId()
            ?? throw new HubException("Veza terminala nema šalter.");

        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Terminal(deskId));
        if (terminals.Add(deskId, Context.ConnectionId))
        {
            logger.LogInformation("Terminal šaltera {DeskId} je povezan.", deskId);
            await NotifyDeskAsync(deskId, connected: true);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.User?.GetDeskId() is { } deskId && terminals.Remove(deskId, Context.ConnectionId))
        {
            logger.LogInformation("Terminal šaltera {DeskId} više nije povezan.", deskId);
            await NotifyDeskAsync(deskId, connected: false);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private Task NotifyDeskAsync(Guid deskId, bool connected) =>
        deskHub.Clients.Group(RealtimeGroups.Desk(deskId))
            .TerminalStatusChanged(new TerminalStatusChangedEvent(deskId, connected, timeProvider.GetUtcNow()));
}

public static class RealtimeServiceCollectionExtensions
{
    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR()
            .AddJsonProtocol(options => ApiDefaults.ConfigureJson(options.PayloadSerializerOptions));
        services.AddSingleton<TerminalConnectionTracker>();
        return services;
    }
}
