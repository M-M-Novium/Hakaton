using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Templates;

/// <summary>
/// Obrasci ustanove i njihova mapiranja (radnik); rute iz contracts/staff-api.md. Ponašanje (tok C) propisuje
/// mvp-flow-a.
/// </summary>
public static class TemplatesEndpoints
{
    private const string Capability = "Obrasci i mapiranja";
    private const string PlannedChange = "mvp-flow-a";

    public static IEndpointRouteBuilder MapTemplatesEndpoints(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/templates")
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Templates");
        staff.MapNotImplemented("GET", string.Empty, Capability, PlannedChange);
        staff.MapNotImplemented("POST", string.Empty, Capability, PlannedChange);
        staff.MapNotImplemented("GET", "/{id:guid}", Capability, PlannedChange);
        staff.MapNotImplemented("GET", "/{id:guid}/file", Capability, PlannedChange);
        staff.MapNotImplemented("PUT", "/{id:guid}", Capability, PlannedChange);
        staff.MapNotImplemented("POST", "/{id:guid}/reanalyze", Capability, PlannedChange);
        staff.MapNotImplemented("DELETE", "/{id:guid}", Capability, PlannedChange);

        return app;
    }
}
