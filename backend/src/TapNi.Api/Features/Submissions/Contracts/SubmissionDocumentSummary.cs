using System.Text.Json.Serialization;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Features.Submissions;

/// <summary>Dokument podneska: <c>{template_id, name, status, error_code?}</c>; <c>error_code</c> samo uz <c>failed</c>.</summary>
public sealed record SubmissionDocumentSummary(
    Guid TemplateId,
    string Name,
    DocumentStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ErrorCode);
