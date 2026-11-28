using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Packages;

/// <summary>
/// Paketi obrazaca (admin). Čitanje paketa za službenika dodaje mvp-flow-a, uređivanje mvp-flow-c.
/// </summary>
public static class PackagesEndpoints
{
    private const string Capability = "Paketi obrazaca";
    private const string PlannedChange = "mvp-flow-a / mvp-flow-c";

    public static IEndpointRouteBuilder MapPackagesEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/packages")
            .RequireAuthorization(AuthPolicies.Admin)
            .WithTags("Packages");
        admin.MapNotImplemented("GET", string.Empty, Capability, PlannedChange);
        admin.MapNotImplemented("POST", string.Empty, Capability, PlannedChange);
        admin.MapNotImplemented("PUT", "/{id:guid}", Capability, PlannedChange);

        return app;
    }
}
