using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Sessions;

/// <summary>Sesije na šalteru (službenik) i preuzimanje sesije (terminal). Ponašanje propisuje mvp-flow-a.</summary>
public static class SessionsEndpoints
{
    private const string Capability = "Sesije na šalteru";
    private const string PlannedChange = "mvp-flow-a";

    public static IEndpointRouteBuilder MapSessionsEndpoints(this IEndpointRouteBuilder app)
    {
        var clerk = app.MapGroup("/api/sessions")
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Sessions");
        clerk.MapNotImplemented("POST", string.Empty, Capability, PlannedChange);
        clerk.MapNotImplemented("GET", "/current", Capability, PlannedChange);
        clerk.MapNotImplemented("POST", "/{id:guid}/cancel", Capability, PlannedChange);

        var terminal = app.MapGroup("/api/terminal")
            .RequireAuthorization(AuthPolicies.Terminal)
            .WithTags("Terminal");
        terminal.MapNotImplemented("GET", "/session", Capability, PlannedChange);

        return app;
    }
}
