using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Features.Processes;

/// <summary>Učitava proces ustanove sa trenutnim poljima (unija potvrđenih mapiranja, <see cref="ProcessFields"/>).</summary>
public static class ProcessFieldsLoader
{
    /// <returns><c>null</c> ako proces ne postoji, obrisan je ili pripada drugoj ustanovi (ponaša se kao nepostojeći).</returns>
    public static async Task<ProcessWithFields?> LoadAsync(
        AppDbContext db, FieldCatalog catalog, Guid processId, Guid institutionId, CancellationToken cancellationToken)
    {
        var process = await db.Processes
            .AsNoTracking()
            .Where(x => x.Id == processId && x.InstitutionId == institutionId && x.DeletedAt == null)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Institution.Slug,
                Mappings = x.Templates
                    .Where(t => t.Template.Status == TemplateStatus.Confirmed && t.Template.DeletedAt == null)
                    .OrderBy(t => t.Position)
                    .Select(t => t.Template.Mapping)
                    .ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken);

        return process is null
            ? null
            : new ProcessWithFields(process.Id, process.Name, ProcessFields.Compute(process.Slug, process.Mappings, catalog));
    }
}
