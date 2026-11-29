using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Realtime;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Trajno briše podneske kojima je prošao rok čuvanja (<c>delete_after</c>, prijem + 24h): vrednosti, sporna polja,
/// dokumente i prazne zapise <c>closed</c> (design.md mvp-flow-a, odluka 5). Za podnesak koji je još bio na listi
/// šalje <c>SubmissionRemoved</c> sa razlogom <c>expired</c>.
/// </summary>
public sealed class SubmissionCleaner(
    IServiceScopeFactory scopes, SubmissionNotifier notifier, TimeProvider timeProvider, ILogger<SubmissionCleaner> logger)
{
    // Pozadinski servis i ručno pokretanje ne smeju da obrišu isto i dvaput jave isti događaj.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <returns>Broj obrisanih podnesaka.</returns>
    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = timeProvider.GetUtcNow();

            var expired = await db.Submissions
                .AsNoTracking()
                .Where(x => x.DeleteAfter <= now)
                .Select(x => new { x.Id, x.DeskId, x.Status })
                .ToListAsync(cancellationToken);
            if (expired.Count == 0)
            {
                return 0;
            }

            var ids = expired.Select(x => x.Id).ToList();
            await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
            {
                await db.SubmissionDocuments.Where(x => ids.Contains(x.SubmissionId)).ExecuteDeleteAsync(cancellationToken);
                await db.Submissions.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            foreach (var submission in expired.Where(x => x.Status != SubmissionStatus.Closed))
            {
                await notifier.RemovedAsync(submission.Id, submission.DeskId, SubmissionRemovalReason.Expired);
            }

            logger.LogInformation("Čišćenje podnesaka: obrisano {Count} kojima je prošao rok čuvanja.", expired.Count);
            return expired.Count;
        }
        finally
        {
            _gate.Release();
        }
    }
}
