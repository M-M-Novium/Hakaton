using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Realtime;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Podnesci šaltera za radnika (contracts/staff-api.md, „Podnesci“): lista, podaci jednog podneska, „Odštampano“ i
/// odbacivanje. Radnik vidi samo podneske svog šaltera; tuđ, zatvoren ili istekao podnesak se ponaša kao nepostojeći.
/// </summary>
public static class StaffSubmissions
{
    public static async Task<IResult> ListAsync(
        ClaimsPrincipal user, AppDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (user.GetDeskId() is not { } deskId)
        {
            return TypedResults.Unauthorized();
        }

        var submissions = await db.Submissions
            .AsNoTracking()
            .Where(Waiting(deskId, timeProvider.GetUtcNow()))
            .OrderBy(x => x.ReceivedAt)
            .ThenBy(x => x.Id)
            .Select(x => new SubmissionSummary(
                x.Id,
                x.DeskId,
                x.Status,
                new SubmissionProcess(x.ProcessId, x.Process.Name),
                x.ReceivedAt,
                x.Documents.Count,
                x.Documents.Count(d => d.Status == DocumentStatus.Failed)))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new SubmissionList(submissions));
    }

    public static async Task<IResult> GetAsync(
        Guid id, ClaimsPrincipal user, HttpContext context, AppDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (user.GetDeskId() is not { } deskId)
        {
            return TypedResults.Unauthorized();
        }

        var row = await db.Submissions
            .AsNoTracking()
            .Where(Waiting(deskId, timeProvider.GetUtcNow()))
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Status,
                Process = new SubmissionProcess(x.ProcessId, x.Process.Name),
                x.ReceivedAt,
                x.DeleteAfter,
                x.Data,
                x.Problems,
                // Redosled dokumenata je redosled obrazaca u procesu.
                Documents = x.Documents
                    .OrderBy(d => db.ProcessTemplates
                        .Where(t => t.ProcessId == x.ProcessId && t.TemplateId == d.TemplateId)
                        .Select(t => (int?)t.Position)
                        .FirstOrDefault() ?? int.MaxValue)
                    .ThenBy(d => d.Template.CreatedAt)
                    .Select(d => new SubmissionDocumentSummary(d.TemplateId, d.Template.Name, d.Status, d.ErrorCode))
                    .ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return SubmissionErrors.SubmissionNotFound();
        }

        // Lični podaci ne ostaju u kešu pregledača ni proxy-ja.
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(new SubmissionDetail(
            row.Id,
            row.Status,
            row.Process,
            row.ReceivedAt,
            row.DeleteAfter,
            SubmissionSnapshot.ParseArray(row.Data),
            SubmissionSnapshot.ParseArray(row.Problems),
            row.Documents));
    }

    /// <summary><c>POST /api/submissions/{id}/printed</c>: trajno brisanje podataka posle štampe.</summary>
    public static Task<IResult> MarkPrintedAsync(
        Guid id, ClaimsPrincipal user, AppDbContext db, SubmissionNotifier notifier, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        CloseAsync(id, printed: true, user, db, notifier, timeProvider, cancellationToken);

    /// <summary><c>DELETE /api/submissions/{id}</c>: isto brisanje, bez štampe.</summary>
    public static Task<IResult> DismissAsync(
        Guid id, ClaimsPrincipal user, AppDbContext db, SubmissionNotifier notifier, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        CloseAsync(id, printed: false, user, db, notifier, timeProvider, cancellationToken);

    /// <summary>
    /// Brišu se vrednosti, sporna polja i dokumenti; ostaje prazan zapis <c>closed</c> do <c>delete_after</c>, da
    /// ponovljen zahtev terminala ne vrati podatke u sistem (design.md mvp-flow-a, odluka 4).
    /// </summary>
    private static async Task<IResult> CloseAsync(
        Guid id,
        bool printed,
        ClaimsPrincipal user,
        AppDbContext db,
        SubmissionNotifier notifier,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetDeskId() is not { } deskId)
        {
            return TypedResults.Unauthorized();
        }

        var status = await db.Submissions
            .Where(Waiting(deskId, timeProvider.GetUtcNow()))
            .Where(x => x.Id == id)
            .Select(x => (SubmissionStatus?)x.Status)
            .SingleOrDefaultAsync(cancellationToken);

        if (status is null)
        {
            return SubmissionErrors.SubmissionNotFound();
        }

        if (printed && status == SubmissionStatus.Rejected)
        {
            return SubmissionErrors.NotPrintable();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.SubmissionDocuments.Where(x => x.SubmissionId == id).ExecuteDeleteAsync(cancellationToken);
        var closed = await db.Submissions
            .Where(x => x.Id == id && x.Status != SubmissionStatus.Closed)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, SubmissionStatus.Closed)
                    .SetProperty(x => x.Data, (string?)null)
                    .SetProperty(x => x.Problems, (string?)null),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Istovremeno zatvaranje iz druge kartice: drugi zahtev zatiče već zatvoren podnesak.
        if (closed == 0)
        {
            return SubmissionErrors.SubmissionNotFound();
        }

        await notifier.RemovedAsync(id, deskId, printed ? SubmissionRemovalReason.Printed : SubmissionRemovalReason.Dismissed);
        return TypedResults.NoContent();
    }

    /// <summary>Podnesak šaltera koji čeka radnika: nije zatvoren i rok čuvanja nije prošao.</summary>
    internal static Expression<Func<Submission, bool>> Waiting(Guid deskId, DateTimeOffset now) =>
        x => x.DeskId == deskId && x.Status != SubmissionStatus.Closed && x.DeleteAfter > now;
}
