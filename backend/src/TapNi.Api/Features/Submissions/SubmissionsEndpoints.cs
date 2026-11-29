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
        staff.MapGet(string.Empty, StaffSubmissions.ListAsync);
        staff.MapGet("/{id:guid}", StaffSubmissions.GetAsync);
        staff.MapPost("/{id:guid}/printed", StaffSubmissions.MarkPrintedAsync);
        staff.MapDelete("/{id:guid}", StaffSubmissions.DismissAsync);

        // Popunjavanje dokumenata (mvp-flow-a grupa 2) čeka dogovor tima o tome ko pravi PDF.
        staff.MapNotImplemented("GET", "/{id:guid}/documents/{templateId:guid}", Capability, PlannedChange);
        staff.MapNotImplemented("POST", "/{id:guid}/documents/{templateId:guid}/retry", Capability, PlannedChange);

        app.MapPost("/api/terminal/submissions", ReceiveSubmission.HandleAsync)
            .RequireAuthorization(AuthPolicies.Terminal)
            .WithTags("Terminal");

        return app;
    }
}
