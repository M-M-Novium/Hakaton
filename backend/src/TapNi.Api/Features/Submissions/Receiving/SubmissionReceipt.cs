namespace TapNi.Api.Features.Submissions;

/// <summary>Potvrda prijema (contracts/schemas/submission-receipt.schema.json).</summary>
public sealed record SubmissionReceipt(string Status, Guid SubmissionId, DateTimeOffset ReceivedAt, bool Duplicate)
{
    public static SubmissionReceipt Accepted(Guid submissionId, DateTimeOffset receivedAt, bool duplicate) =>
        new("accepted", submissionId, receivedAt, duplicate);
}
