using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Podnesci šaltera i dokumenti (radnik) i predaja odgovora korisnika (terminal); rute iz
/// contracts/staff-api.md i contracts/terminal-api.md. Ponašanje propisuje mvp-flow-a.
/// </summary>
public static class SubmissionsEndpoints
{
    private const string Capability = "Podnesci";
    private const string PlannedChange = "mvp-flow-a";

    public static IEndpointRouteBuilder MapSubmissionsEndpoints(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/submissions")
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Submissions");
        staff.MapNotImplemented("GET", string.Empty, Capability, PlannedChange);
        staff.MapNotImplemented("GET", "/{id:guid}", Capability, PlannedChange);
        staff.MapNotImplemented("GET", "/{id:guid}/documents/{templateId:guid}", Capability, PlannedChange);
        staff.MapNotImplemented("POST", "/{id:guid}/documents/{templateId:guid}/retry", Capability, PlannedChange);
        staff.MapNotImplemented("POST", "/{id:guid}/printed", Capability, PlannedChange);
        staff.MapNotImplemented("DELETE", "/{id:guid}", Capability, PlannedChange);

        app.MapNotImplemented("POST", "/api/terminal/submissions", Capability, PlannedChange)
            .RequireAuthorization(AuthPolicies.Terminal)
            .WithTags("Terminal");

        return app;
    }
}
