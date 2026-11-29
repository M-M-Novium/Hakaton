using System.Text.Json.Nodes;

namespace TapNi.Api.Features.Submissions;

/// <summary>Odgovor korisnika koji odgovara šemi (contracts/schemas/submission.schema.json).</summary>
public sealed record SubmissionRequest(Guid SubmissionId, Guid ProcessId, JsonObject Values);
