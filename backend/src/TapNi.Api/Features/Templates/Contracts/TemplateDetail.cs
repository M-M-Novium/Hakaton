using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Features.Templates;

/// <summary>Obrazac sa mapiranjem u obliku contracts/schemas/analysis-result.schema.json.</summary>
public sealed record TemplateDetail(
    Guid Id,
    string Name,
    TemplateStatus Status,
    string? AnalyzerVersion,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int ProcessCount,
    JsonObject? Mapping);
