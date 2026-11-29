using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Templates;

/// <summary>
/// Čitanje obrazaca ustanove (contracts/staff-api.md, „Obrasci“): lista, jedan obrazac sa mapiranjem i originalni PDF.
/// Obrasci druge ustanove i obrisani obrasci se ponašaju kao nepostojeći.
/// </summary>
public static class StaffTemplates
{
    public static async Task<IResult> ListAsync(ClaimsPrincipal user, AppDbContext db, CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var templates = await Visible(db, institutionId)
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Name)
            .Select(x => new TemplateSummary(
                x.Id,
                x.Name,
                x.Status,
                x.AnalyzerVersion,
                x.CreatedAt,
                x.UpdatedAt,
                db.ProcessTemplates.Count(pt => pt.TemplateId == x.Id && pt.Process.DeletedAt == null)))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new TemplateList(templates));
    }

    public static async Task<IResult> GetAsync(Guid id, ClaimsPrincipal user, AppDbContext db, CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var template = await LoadDetailAsync(db, id, institutionId, cancellationToken);
        return template is null ? TemplateErrors.TemplateNotFound() : TypedResults.Ok(template);
    }

    /// <summary>Originalni prazan PDF, za pregled pored mapiranja; ne sadrži ništa lično.</summary>
    public static async Task<IResult> GetFileAsync(
        Guid id, ClaimsPrincipal user, HttpContext context, AppDbContext db, CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var template = await Visible(db, institutionId)
            .Where(x => x.Id == id)
            .Select(x => new { x.Name, x.OriginalFile })
            .SingleOrDefaultAsync(cancellationToken);
        if (template is null)
        {
            return TemplateErrors.TemplateNotFound();
        }

        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(template.Name + ".pdf");
        context.Response.Headers.ContentDisposition = disposition.ToString();
        context.Response.Headers.CacheControl = "private, no-cache";
        return TypedResults.File(template.OriginalFile, "application/pdf");
    }

    /// <summary>Obrasci ustanove koji nisu obrisani.</summary>
    internal static IQueryable<FormTemplate> Visible(AppDbContext db, Guid institutionId) =>
        db.FormTemplates.Where(x => x.InstitutionId == institutionId && x.DeletedAt == null);

    internal static async Task<TemplateDetail?> LoadDetailAsync(
        AppDbContext db, Guid id, Guid institutionId, CancellationToken cancellationToken)
    {
        var template = await Visible(db, institutionId)
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Status,
                x.AnalyzerVersion,
                x.CreatedAt,
                x.UpdatedAt,
                x.Mapping,
                ProcessCount = db.ProcessTemplates.Count(pt => pt.TemplateId == x.Id && pt.Process.DeletedAt == null),
            })
            .SingleOrDefaultAsync(cancellationToken);

        return template is null
            ? null
            : new TemplateDetail(
                template.Id,
                template.Name,
                template.Status,
                template.AnalyzerVersion,
                template.CreatedAt,
                template.UpdatedAt,
                template.ProcessCount,
                ParseMapping(template.Mapping));
    }

    internal static JsonObject? ParseMapping(string? mapping)
    {
        try
        {
            return string.IsNullOrEmpty(mapping) ? null : JsonNode.Parse(mapping) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
