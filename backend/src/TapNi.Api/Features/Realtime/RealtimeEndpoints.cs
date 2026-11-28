using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.SignalR;
using TapNi.Api.Infrastructure.Realtime;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Realtime;

public sealed record PingResponse(Guid PingId, DateTimeOffset SentAt, bool TerminalConnected);

/// <summary>Hubovi kanala uživo i probni signal od kraja do kraja (contracts/realtime-events.md).</summary>
public static class RealtimeEndpoints
{
    public static IEndpointRouteBuilder MapRealtimeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHub<DeskHub>("/hubs/desk");
        app.MapHub<TerminalHub>("/hubs/terminal");

        app.MapPost("/api/realtime/ping", SendPingAsync)
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Realtime");

        return app;
    }

    /// <summary>Signal ide REST-om pa kroz oba huba, da se proveri ceo put, a ne samo WebSocket.</summary>
    private static async Task<Results<Ok<PingResponse>, ProblemHttpResult>> SendPingAsync(
        ClaimsPrincipal user,
        IHubContext<DeskHub, IDeskClient> deskHub,
        IHubContext<TerminalHub, ITerminalClient> terminalHub,
        TerminalConnectionTracker terminals,
        TimeProvider timeProvider)
    {
        if (user.GetDeskId() is not { } deskId || user.GetUserId() is not { } userId)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Nalog nije vezan za šalter",
                detail: "Probni signal može da pošalje samo službenik šaltera.");
        }

        var ping = new PingEvent(Guid.CreateVersion7(), deskId, timeProvider.GetUtcNow(), new PingSender(userId, user.GetDisplayName()));
        await Task.WhenAll(
            deskHub.Clients.Group(RealtimeGroups.Desk(deskId)).Ping(ping),
            terminalHub.Clients.Group(RealtimeGroups.Terminal(deskId)).Ping(ping));

        return TypedResults.Ok(new PingResponse(ping.PingId, ping.SentAt, terminals.IsConnected(deskId)));
    }
}
