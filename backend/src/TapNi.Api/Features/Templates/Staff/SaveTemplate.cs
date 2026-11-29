using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Pdf;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Templates;

/// <summary>
/// <c>PUT /api/templates/{id}</c>: naziv i potvrđeno mapiranje (contracts/staff-api.md). Server proverava pravila
/// (<see cref="MappingRules"/>) prema sačuvanom PDF-u i da izmena ne pravi sukob tipova u procesima u kojima je obrazac;
/// tada je obrazac <c>confirmed</c>, a izmena odmah važi u svim tim procesima.
/// </summary>
public static class SaveTemplate
{
    /// <summary>Mapiranje od 500 polja sa opcijama i mestima upisa staje u ovo.</summary>
    private const int MaxBodyBytes = 2 * 1024 * 1024;

    public static async Task<IResult> SaveAsync(
        Guid id,
        HttpRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        FieldCatalog catalog,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var template = await StaffTemplates.Visible(db, institutionId)
            .Include(x => x.Institution)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (template is null)
        {
            return TemplateErrors.TemplateNotFound();
        }

        var body = await JsonBody.ReadObjectAsync(request, MaxBodyBytes, cancellationToken);
        if (body is null || body.Any(property => property.Key is not ("name" or "mapping"))
            || ReadName(body) is not { } name
            || body["mapping"] is not JsonObject mapping
            || !MappingRules.HasDocumentShape(mapping))
        {
            return TemplateErrors.InvalidRequest(
                "Telo mora biti {\"name\": \"…\", \"mapping\": {…}}: naziv do 200 znakova i mapiranje u obliku rezultata analize.");
        }

        if (PdfFormInspector.Read(template.OriginalFile) is not { } layout)
        {
            return TemplateErrors.AnalysisFailed(AnalyzerAnalysisResult.UnreadableFile);
        }

        var errors = MappingRules.Validate(mapping, catalog, layout);
        if (errors.Count > 0)
        {
            return TemplateErrors.InvalidMapping(errors);
        }

        // Verzija analizatora je ona koja je dala predlog (spec form-templates, „Potvrda mapiranja“), ne ona koju šalje klijent.
        if (template.AnalyzerVersion is { } version)
        {
            mapping["analyzer_version"] = version;
        }

        var stored = mapping.ToJsonString();
        if (await ConflictsAsync(db, catalog, template, stored, cancellationToken) is { } conflict)
        {
            return TemplateErrors.FieldConflict(conflict.Keys, conflict.Processes);
        }

        template.Name = name;
        template.Mapping = stored;
        template.Status = TemplateStatus.Confirmed;
        template.UpdatedAt = DatabaseClock.Now(timeProvider);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(await StaffTemplates.LoadDetailAsync(db, id, institutionId, cancellationToken));
    }

    private static string? ReadName(JsonObject body) =>
        body["name"] is JsonValue value && value.TryGetValue<string>(out var name)
        && name.Trim() is { Length: > 0 and <= TemplateLimits.MaxNameLength } trimmed
            ? trimmed
            : null;

    /// <summary>Sukobi tipova u procesima obrasca kad bi njegovo mapiranje bilo <paramref name="newMapping"/>.</summary>
    private static async Task<(List<string> Keys, List<TemplateProcess> Processes)?> ConflictsAsync(
        AppDbContext db, FieldCatalog catalog, FormTemplate template, string newMapping, CancellationToken cancellationToken)
    {
        var processes = await db.Processes
            .AsNoTracking()
            .Where(x => x.DeletedAt == null && x.Templates.Any(t => t.TemplateId == template.Id))
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Templates = x.Templates
                    .Where(t => t.Template.DeletedAt == null)
                    .OrderBy(t => t.Position)
                    .Select(t => new { t.TemplateId, t.Template.Status, t.Template.Mapping })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var keys = new List<string>();
        var affected = new List<TemplateProcess>();
        foreach (var process in processes)
        {
            var mappings = process.Templates
                .Where(t => t.TemplateId == template.Id || t.Status == TemplateStatus.Confirmed)
                .Select(t => t.TemplateId == template.Id ? newMapping : t.Mapping);
            var conflicts = ProcessFields.FindTypeConflicts(template.Institution.Slug, mappings, catalog);
            if (conflicts.Count > 0)
            {
                affected.Add(new TemplateProcess(process.Id, process.Name));
                keys.AddRange(conflicts.Where(key => !keys.Contains(key)));
            }
        }

        return keys.Count > 0 ? (keys, affected) : null;
    }
}
