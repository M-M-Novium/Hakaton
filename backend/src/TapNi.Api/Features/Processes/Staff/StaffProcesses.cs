using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// Procesi ustanove za radnika (contracts/staff-api.md, „Procesi“): lista, jedan proces sa poljima i brisanje.
/// Polja se računaju pri svakom čitanju (design.md mvp-flow-a, odluka 2). Procesi druge ustanove i obrisani procesi
/// se ponašaju kao nepostojeći.
/// </summary>
public static class StaffProcesses
{
    public static async Task<IResult> ListAsync(
        ClaimsPrincipal user, AppDbContext db, FieldCatalog catalog, IOptions<PublicApiOptions> publicApi, CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var processes = await LoadAsync(db, catalog, publicApi.Value, institutionId, null, cancellationToken);
        return TypedResults.Ok(new ProcessList(processes
            .Select(x => new ProcessSummary(x.Id, x.Name, x.Templates, x.FieldCount, x.QrText, x.CreatedAt, x.UpdatedAt))
            .ToList()));
    }

    public static async Task<IResult> GetAsync(
        Guid id, ClaimsPrincipal user, AppDbContext db, FieldCatalog catalog, IOptions<PublicApiOptions> publicApi, CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var process = await LoadDetailAsync(db, catalog, publicApi.Value, institutionId, id, cancellationToken);
        return process is null ? ProcessErrors.ProcessNotFound() : TypedResults.Ok(process);
    }

    /// <summary>
    /// Proces se briše, a obrasci ostaju. Podnesci koji čekaju na šalteru ostaju dok se ne odštampaju ili odbace, pa
    /// red ostaje (<see cref="Process.DeletedAt"/>); QR kod obrisanog procesa daje <c>404 process_not_found</c>.
    /// </summary>
    public static async Task<IResult> DeleteAsync(
        Guid id, ClaimsPrincipal user, AppDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var process = await Visible(db, institutionId).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (process is null)
        {
            return ProcessErrors.ProcessNotFound();
        }

        process.DeletedAt = DatabaseClock.Now(timeProvider);
        process.UpdatedAt = process.DeletedAt.Value;
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>Procesi ustanove koji nisu obrisani.</summary>
    internal static IQueryable<Process> Visible(AppDbContext db, Guid institutionId) =>
        db.Processes.Where(x => x.InstitutionId == institutionId && x.DeletedAt == null);

    internal static async Task<ProcessDetail?> LoadDetailAsync(
        AppDbContext db, FieldCatalog catalog, PublicApiOptions publicApi, Guid institutionId, Guid id, CancellationToken cancellationToken) =>
        (await LoadAsync(db, catalog, publicApi, institutionId, id, cancellationToken)).SingleOrDefault();

    private static async Task<IReadOnlyList<ProcessDetail>> LoadAsync(
        AppDbContext db, FieldCatalog catalog, PublicApiOptions publicApi, Guid institutionId, Guid? id, CancellationToken cancellationToken)
    {
        var rows = await Visible(db, institutionId)
            .AsNoTracking()
            .Where(x => id == null || x.Id == id)
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.CreatedAt,
                x.UpdatedAt,
                x.Institution.Slug,
                Templates = x.Templates
                    .Where(t => t.Template.DeletedAt == null)
                    .OrderBy(t => t.Position)
                    .Select(t => new { t.TemplateId, t.Template.Name, t.Template.Status, t.Template.Mapping })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(row =>
        {
            var fields = ProcessFields.Compute(
                row.Slug,
                row.Templates.Where(t => t.Status == TemplateStatus.Confirmed).Select(t => t.Mapping),
                catalog);
            return new ProcessDetail(
                row.Id,
                row.Name,
                row.Templates.Select(t => new ProcessTemplateItem(t.TemplateId, t.Name)).ToList(),
                fields.Count,
                ProcessQrText.For(publicApi.BaseUrl, row.Id),
                row.CreatedAt,
                row.UpdatedAt,
                fields);
        }).ToList();
    }
}
