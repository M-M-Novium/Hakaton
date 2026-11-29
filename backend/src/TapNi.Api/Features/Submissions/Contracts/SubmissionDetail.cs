using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Realtime;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// <c>GET /api/submissions/{id}</c> (contracts/staff-api.md). Primljen podnesak nosi vrednosti
/// (<c>{key, label, type, value, display_value?}</c>), odbijen samo sporna polja (<c>{key, label, reason}</c>).
/// Jedini odgovor API-ja koji nosi vrednosti polja.
/// </summary>
public sealed record SubmissionDetail(
    Guid SubmissionId,
    SubmissionStatus Status,
    SubmissionProcess Process,
    DateTimeOffset ReceivedAt,
    DateTimeOffset DeleteAfter,
    JsonArray Values,
    JsonArray Problems,
    IReadOnlyList<SubmissionDocumentSummary> Documents);
