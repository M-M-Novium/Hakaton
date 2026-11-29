using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// <c>GET /api/public/processes/{id}</c> (contracts/phone-api.md): bez prijave, samo ustanova, naziv procesa i polja.
/// Ruta ima ograničenje broja zahteva po adresi (<see cref="ProcessesServiceCollectionExtensions.PublicRateLimitPolicy"/>).
/// </summary>
public static class PublicProcesses
{
    public static async Task<IResult> GetFieldsAsync(Guid id, AppDbContext db, FieldCatalog catalog, CancellationToken cancellationToken)
    {
        var process = await db.Processes
            .AsNoTracking()
            .Where(x => x.Id == id && x.DeletedAt == null)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Institution = new PublicInstitution(x.Institution.Id, x.Institution.Slug, x.Institution.Name),
                Mappings = x.Templates
                    .Where(t => t.Template.Status == TemplateStatus.Confirmed && t.Template.DeletedAt == null)
                    .OrderBy(t => t.Position)
                    .Select(t => t.Template.Mapping)
                    .ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (process is null)
        {
            return ProcessErrors.ProcessNotFound();
        }

        var fields = ProcessFields.Compute(process.Institution.Slug, process.Mappings, catalog);
        return TypedResults.Ok(new PublicProcessFields(1, process.Id, process.Institution, process.Name, fields));
    }
}
