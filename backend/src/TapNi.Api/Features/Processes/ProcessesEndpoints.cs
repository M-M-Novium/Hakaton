using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// Procesi ustanove (radnik, contracts/staff-api.md) i javna polja procesa za aplikaciju korisnika
/// (bez prijave, contracts/phone-api.md); mvp-flow-a grupa 3.
/// </summary>
public static class ProcessesEndpoints
{
    public static IEndpointRouteBuilder MapProcessesEndpoints(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/processes")
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Processes");
        staff.MapGet(string.Empty, StaffProcesses.ListAsync);
        staff.MapPost(string.Empty, SaveProcess.CreateAsync);
        staff.MapGet("/{id:guid}", StaffProcesses.GetAsync);
        staff.MapPut("/{id:guid}", SaveProcess.UpdateAsync);
        staff.MapDelete("/{id:guid}", StaffProcesses.DeleteAsync);

        // Polja procesa ne sadrže lične podatke; QR kod procesa je javan (TAPNI_SPEC.md 4.4).
        app.MapGet("/api/public/processes/{id:guid}", PublicProcesses.GetFieldsAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ProcessesServiceCollectionExtensions.PublicRateLimitPolicy)
            .WithTags("Public");

        return app;
    }
}
