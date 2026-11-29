using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Dokumenti podneska za radnika (contracts/staff-api.md, „Dokumenti“): preuzimanje popunjenog PDF-a i ponovno
/// pravljenje neuspelog dokumenta. Samo za podnesak svog šaltera koji još čeka.
/// </summary>
public static class SubmissionDocuments
{
    public static async Task<IResult> GetAsync(
        Guid id,
        Guid templateId,
        ClaimsPrincipal user,
        HttpContext context,
        AppDbContext db,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetDeskId() is not { } deskId)
        {
            return TypedResults.Unauthorized();
        }

        var document = await db.Submissions
            .AsNoTracking()
            .Where(StaffSubmissions.Waiting(deskId, timeProvider.GetUtcNow()))
            .Where(x => x.Id == id)
            .SelectMany(x => x.Documents)
            .Where(x => x.TemplateId == templateId)
            .Select(x => new { x.Status, x.File, x.ErrorCode, x.Template.Name })
            .SingleOrDefaultAsync(cancellationToken);

        if (document is null)
        {
            return SubmissionErrors.DocumentNotFound();
        }

        if (document.Status != DocumentStatus.Ready || document.File is null)
        {
            return SubmissionErrors.DocumentFailed(document.ErrorCode);
        }

        // Prikaz u pregledaču (ne preuzimanje), sa nazivom obrasca; popunjen dokument se ne kešira.
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(document.Name + ".pdf");
        context.Response.Headers.ContentDisposition = disposition.ToString();
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.File(document.File, "application/pdf");
    }

    public static async Task<IResult> RetryAsync(
        Guid id,
        Guid templateId,
        ClaimsPrincipal user,
        AppDbContext db,
        SubmissionDocumentBuilder builder,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetDeskId() is not { } deskId)
        {
            return TypedResults.Unauthorized();
        }

        var visible = await db.Submissions
            .Where(StaffSubmissions.Waiting(deskId, timeProvider.GetUtcNow()))
            .AnyAsync(x => x.Id == id, cancellationToken);
        if (!visible)
        {
            return SubmissionErrors.DocumentNotFound();
        }

        var document = await builder.RebuildAsync(id, templateId, cancellationToken);
        return document is null ? SubmissionErrors.DocumentNotFound() : TypedResults.Ok(document);
    }
}
