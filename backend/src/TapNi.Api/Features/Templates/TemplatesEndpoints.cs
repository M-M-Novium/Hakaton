using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Templates;

/// <summary>Obrasci i mapiranja (admin). Ponašanje propisuje mvp-flow-c.</summary>
public static class TemplatesEndpoints
{
    private const string Capability = "Obrasci i mapiranja";
    private const string PlannedChange = "mvp-flow-c";

    public static IEndpointRouteBuilder MapTemplatesEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/templates")
            .RequireAuthorization(AuthPolicies.Admin)
            .WithTags("Templates");
        admin.MapNotImplemented("GET", string.Empty, Capability, PlannedChange);
        admin.MapNotImplemented("POST", string.Empty, Capability, PlannedChange);
        admin.MapNotImplemented("GET", "/{id:guid}", Capability, PlannedChange);
        admin.MapNotImplemented("PUT", "/{id:guid}/mapping", Capability, PlannedChange);

        return app;
    }
}
