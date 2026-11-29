using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Templates;

/// <summary>
/// Obrasci ustanove i njihova mapiranja (radnik); rute iz contracts/staff-api.md, „Obrasci“ (tok C, mvp-flow-a
/// grupa 3).
/// </summary>
public static class TemplatesEndpoints
{
    public static IEndpointRouteBuilder MapTemplatesEndpoints(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/templates")
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("Templates");
        staff.MapGet(string.Empty, StaffTemplates.ListAsync);
        staff.MapPost(string.Empty, UploadTemplate.UploadAsync);
        staff.MapGet("/{id:guid}", StaffTemplates.GetAsync);
        staff.MapGet("/{id:guid}/file", StaffTemplates.GetFileAsync);
        staff.MapPut("/{id:guid}", SaveTemplate.SaveAsync);
        staff.MapPost("/{id:guid}/reanalyze", UploadTemplate.ReanalyzeAsync);
        staff.MapDelete("/{id:guid}", DeleteTemplate.DeleteAsync);

        return app;
    }
}
