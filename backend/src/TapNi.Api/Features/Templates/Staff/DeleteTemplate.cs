using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Templates;

/// <summary>
/// <c>DELETE /api/templates/{id}</c> (contracts/staff-api.md; spec form-templates, „Brisanje obrasca ne ostavlja proces
/// praznim“): odbija se ako bi neki proces ostao bez obrazaca; inače se obrazac uklanja iz procesa i briše. Red ostaje
/// (<see cref="FormTemplate.DeletedAt"/>) dok ga koriste dokumenti podnesaka koji čekaju.
/// </summary>
public static class DeleteTemplate
{
    public static async Task<IResult> DeleteAsync(
        Guid id, ClaimsPrincipal user, AppDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var template = await StaffTemplates.Visible(db, institutionId).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (template is null)
        {
            return TemplateErrors.TemplateNotFound();
        }

        var onlyTemplateOf = await db.Processes
            .Where(x => x.DeletedAt == null
                        && x.Templates.Any(t => t.TemplateId == id)
                        && x.Templates.All(t => t.TemplateId == id))
            .OrderBy(x => x.Name)
            .Select(x => new TemplateProcess(x.Id, x.Name))
            .ToListAsync(cancellationToken);
        if (onlyTemplateOf.Count > 0)
        {
            return TemplateErrors.TemplateInUse(onlyTemplateOf,
                "Obrazac je jedini u ovim procesima; prvo im dodaj drugi obrazac ili ih obriši.");
        }

        // Iz svakog procesa se uklanja, a ostali obrasci zadržavaju redosled bez praznine.
        var links = await db.ProcessTemplates.Where(x => x.TemplateId == id).ToListAsync(cancellationToken);
        var processIds = links.Select(x => x.ProcessId).ToHashSet();
        db.ProcessTemplates.RemoveRange(links);
        var remaining = await db.ProcessTemplates
            .Where(x => processIds.Contains(x.ProcessId) && x.TemplateId != id)
            .ToListAsync(cancellationToken);
        var now = DatabaseClock.Now(timeProvider);
        foreach (var group in remaining.GroupBy(x => x.ProcessId))
        {
            var position = 0;
            foreach (var link in group.OrderBy(x => x.Position))
            {
                link.Position = position++;
            }
        }

        foreach (var process in await db.Processes.Where(x => processIds.Contains(x.Id)).ToListAsync(cancellationToken))
        {
            process.UpdatedAt = now;
        }

        template.DeletedAt = now;
        template.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
