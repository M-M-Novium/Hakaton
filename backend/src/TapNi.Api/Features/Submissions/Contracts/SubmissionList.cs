using TapNi.Api.Infrastructure.Realtime;

namespace TapNi.Api.Features.Submissions;

/// <summary><c>GET /api/submissions</c>: podnesci šaltera na čekanju, najstariji prvi.</summary>
public sealed record SubmissionList(IReadOnlyList<SubmissionSummary> Submissions);
