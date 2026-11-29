namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>Telo događaja <c>SubmissionRemoved</c> (contracts/realtime-events.md).</summary>
public sealed record SubmissionRemovedEvent(Guid SubmissionId, Guid DeskId, SubmissionRemovalReason Reason);
