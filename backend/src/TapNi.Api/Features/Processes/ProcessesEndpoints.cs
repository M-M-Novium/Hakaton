using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// Procesi ustanove (radnik, contracts/staff-api.md) i javna polja procesa za aplikaciju korisnika
/// (bez prijave, contracts/phone-api.md). Ponašanje propisuje mvp-flow-a.
/// </summary>
public static class ProcessesEndpoints
{
    private const string Capability = "Procesi";
    private const string PlannedChange = "mvp-flow-a";

    public static IEndpointRouteBuilder MapProcessesEndpoints(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/processes")
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Processes");
        staff.MapNotImplemented("GET", string.Empty, Capability, PlannedChange);
        staff.MapNotImplemented("POST", string.Empty, Capability, PlannedChange);
        staff.MapNotImplemented("GET", "/{id:guid}", Capability, PlannedChange);
        staff.MapNotImplemented("PUT", "/{id:guid}", Capability, PlannedChange);
        staff.MapNotImplemented("DELETE", "/{id:guid}", Capability, PlannedChange);

        // Polja procesa ne sadrže lične podatke; QR kod procesa je javan (TAPNI_SPEC.md 4.4).
        app.MapNotImplemented("GET", "/api/public/processes/{id:guid}", Capability, PlannedChange)
            .AllowAnonymous()
            .WithTags("Public");

        return app;
    }
}
