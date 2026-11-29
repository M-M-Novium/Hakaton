using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.SignalR;
using TapNi.Api.Infrastructure.Realtime;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Realtime;

/// <summary>Odgovor na probni signal (contracts/realtime-events.md, „REST rute vezane za kanal“).</summary>
public sealed record PingResponse(Guid PingId, DateTimeOffset SentAt);

/// <summary>Hub kanala uživo i probni signal od kraja do kraja (contracts/realtime-events.md).</summary>
public static class RealtimeEndpoints
{
    public static IEndpointRouteBuilder MapRealtimeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHub<DeskHub>("/hubs/desk");

        app.MapPost("/api/realtime/ping", SendPingAsync)
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Realtime");

        return app;
    }

    /// <summary>Signal ide REST-om pa kroz hub, da se proveri ceo put, a ne samo WebSocket.</summary>
    private static async Task<Results<Ok<PingResponse>, ProblemHttpResult>> SendPingAsync(
        ClaimsPrincipal user,
        IHubContext<DeskHub, IDeskClient> deskHub,
        TimeProvider timeProvider)
    {
        // Politika Clerk već traži šalter; provera ostaje kao zaštita ako se politika rute promeni.
        if (user.GetDeskId() is not { } deskId || user.GetUserId() is not { } userId)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Nalog nije vezan za šalter",
                detail: "Probni signal može da pošalje samo radnik šaltera.");
        }

        var ping = new PingEvent(Guid.CreateVersion7(), deskId, timeProvider.GetUtcNow(), new PingSender(userId, user.GetDisplayName()));
        await deskHub.Clients.Group(RealtimeGroups.Desk(deskId)).Ping(ping);

        return TypedResults.Ok(new PingResponse(ping.PingId, ping.SentAt));
    }
}
