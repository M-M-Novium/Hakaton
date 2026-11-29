using Microsoft.AspNetCore.SignalR;
using TapNi.Api.Infrastructure.Realtime;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Obaveštava WebApp šaltera o podnescima (contracts/realtime-events.md). Događaji su obaveštenja, ne izvor istine:
/// neuspelo slanje se samo beleži, jer WebApp posle povratka veze sam učita listu.
/// </summary>
public sealed class SubmissionNotifier(IHubContext<DeskHub, IDeskClient> hub, ILogger<SubmissionNotifier> logger)
{
    public async Task ReceivedAsync(SubmissionSummary submission)
    {
        try
        {
            await hub.Clients.Group(RealtimeGroups.Desk(submission.DeskId)).SubmissionReceived(submission);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Događaj SubmissionReceived za podnesak {SubmissionId} nije poslat.", submission.SubmissionId);
        }
    }

    public async Task RemovedAsync(Guid submissionId, Guid deskId, SubmissionRemovalReason reason)
    {
        try
        {
            await hub.Clients.Group(RealtimeGroups.Desk(deskId)).SubmissionRemoved(new SubmissionRemovedEvent(submissionId, deskId, reason));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Događaj SubmissionRemoved za podnesak {SubmissionId} nije poslat.", submissionId);
        }
    }
}
