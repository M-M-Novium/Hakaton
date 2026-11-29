using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>
/// Stavka liste podnesaka šaltera i telo događaja <c>SubmissionReceived</c> (contracts/staff-api.md,
/// contracts/realtime-events.md). Ne nosi vrednosti polja.
/// </summary>
public sealed record SubmissionSummary(
    Guid SubmissionId,
    Guid DeskId,
    SubmissionStatus Status,
    SubmissionProcess Process,
    DateTimeOffset ReceivedAt,
    int DocumentCount,
    int FailedDocumentCount);
