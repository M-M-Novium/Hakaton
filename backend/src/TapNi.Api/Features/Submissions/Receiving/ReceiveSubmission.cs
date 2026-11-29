using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Realtime;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// <c>POST /api/terminal/submissions</c> (contracts/terminal-api.md; design.md mvp-flow-a, odluka 4): oblik, proces
/// ustanove šaltera, jedan red po <c>submission_id</c>, verifikacija, pa <c>received</c> sa vrednostima ili
/// <c>rejected</c> samo sa spornim poljima. Telo zahteva se ne loguje; log nosi identifikator i ključeve polja.
/// </summary>
public static class ReceiveSubmission
{
    public const string LoggerName = "TapNi.Api.Features.Submissions.ReceiveSubmission";

    public static async Task<IResult> HandleAsync(
        HttpRequest request,
        ClaimsPrincipal terminal,
        AppDbContext db,
        FieldCatalog catalog,
        SubmissionValidator validator,
        SubmissionNotifier notifier,
        SubmissionDocumentBuilder documents,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (terminal.GetDeskId() is not { } deskId || terminal.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        if (await SubmissionRequestReader.ReadAsync(request, cancellationToken) is not { } submission)
        {
            return SubmissionErrors.InvalidRequest();
        }

        var process = await ProcessFieldsLoader.LoadAsync(db, catalog, submission.ProcessId, institutionId, cancellationToken);
        if (process is null)
        {
            return SubmissionErrors.ProcessNotFound();
        }

        var existing = await db.Submissions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == submission.SubmissionId, cancellationToken);
        if (existing is not null)
        {
            return Repeat(existing);
        }

        var problems = validator.Validate(process.Fields, submission.Values);
        var receivedAt = ToDatabasePrecision(timeProvider.GetUtcNow());
        var row = new Submission
        {
            Id = submission.SubmissionId,
            DeskId = deskId,
            ProcessId = process.Id,
            ReceivedAt = receivedAt,
            DeleteAfter = receivedAt + SubmissionRetention.Period,
        };

        var storedValues = SubmissionSnapshot.Values(process.Fields, submission.Values);
        if (problems.Count == 0)
        {
            row.Status = SubmissionStatus.Received;
            row.Data = storedValues.ToJsonString();
        }
        else
        {
            // Odbijen odgovor ne ostavlja nijednu vrednost (TAPNI_SPEC.md 4.3).
            row.Status = SubmissionStatus.Rejected;
            row.Problems = SubmissionSnapshot.Problems(problems, process.Fields, catalog).ToJsonString();
        }

        db.Submissions.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Isti odgovor je istovremeno stigao dvaput; jedinstveni ključ je propustio samo jedan red.
            db.ChangeTracker.Clear();
            var winner = await db.Submissions.AsNoTracking().SingleAsync(x => x.Id == submission.SubmissionId, cancellationToken);
            return Repeat(winner);
        }

        // Dokumenti prihvaćenog podneska (odluka 4, korak 5); neuspeh dokumenta ne poništava prijem.
        IReadOnlyList<SubmissionDocument> built = problems.Count == 0
            ? await documents.BuildAllAsync(row.Id, process.Id, storedValues, cancellationToken)
            : [];

        // WebApp šaltera dobija stavku liste i za prihvaćen i za odbijen odgovor (odluka 4, korak 6).
        await notifier.ReceivedAsync(new SubmissionSummary(
            row.Id,
            deskId,
            row.Status,
            new SubmissionProcess(process.Id, process.Name),
            receivedAt,
            built.Count,
            built.Count(document => document.Status == DocumentStatus.Failed)));

        var logger = loggerFactory.CreateLogger(LoggerName);
        if (problems.Count == 0)
        {
            logger.LogInformation("Podnesak {SubmissionId} primljen na šalteru {DeskId}.", row.Id, deskId);
            return TypedResults.Ok(SubmissionReceipt.Accepted(row.Id, receivedAt, duplicate: false));
        }

        logger.LogInformation(
            "Podnesak {SubmissionId} na šalteru {DeskId} odbijen; sporna polja: {Fields}.",
            row.Id, deskId, string.Join(", ", problems.Select(problem => $"{problem.Key} ({problem.Reason})")));
        return SubmissionErrors.InvalidSubmission(row.Id, problems);
    }

    /// <summary>Ponovljen <c>submission_id</c>: isti ishod kao prvi put, bez novog reda (contracts/terminal-api.md, „Pravila“).</summary>
    private static IResult Repeat(Submission existing) =>
        existing.Status switch
        {
            SubmissionStatus.Received => TypedResults.Ok(SubmissionReceipt.Accepted(existing.Id, existing.ReceivedAt, duplicate: true)),
            SubmissionStatus.Rejected => SubmissionErrors.InvalidSubmission(existing.Id, SubmissionSnapshot.ReadProblems(existing.Problems)),
            _ => SubmissionErrors.SubmissionClosed(),
        };

    /// <summary>PostgreSQL čuva mikrosekunde; potvrda na ponovljeno slanje mora da nosi isto vreme kao prva.</summary>
    private static DateTimeOffset ToDatabasePrecision(DateTimeOffset value) =>
        new(value.UtcTicks - (value.UtcTicks % 10), TimeSpan.Zero);
}
