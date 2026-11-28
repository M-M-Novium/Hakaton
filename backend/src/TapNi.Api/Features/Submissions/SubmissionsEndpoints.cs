using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Submissions;

/// <summary>Podnesci i dokumenti (službenik) i relej omotača (terminal). Ponašanje propisuje mvp-flow-a.</summary>
public static class SubmissionsEndpoints
{
    private const string Capability = "Podnesci";
    private const string PlannedChange = "mvp-flow-a";

    public static IEndpointRouteBuilder MapSubmissionsEndpoints(this IEndpointRouteBuilder app)
    {
        var clerk = app.MapGroup("/api/submissions")
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Submissions");
        clerk.MapNotImplemented("GET", "/{id:guid}", Capability, PlannedChange);
        clerk.MapNotImplemented("GET", "/{id:guid}/documents/{templateId:guid}", Capability, PlannedChange);
        clerk.MapNotImplemented("POST", "/{id:guid}/documents/{templateId:guid}/retry", Capability, PlannedChange);
        clerk.MapNotImplemented("POST", "/{id:guid}/printed", Capability, PlannedChange);

        var terminal = app.MapGroup("/api/terminal")
            .RequireAuthorization(AuthPolicies.Terminal)
            .WithTags("Terminal");
        terminal.MapNotImplemented("POST", "/sessions/{id:guid}/submission", Capability, PlannedChange);

        return app;
    }
}
