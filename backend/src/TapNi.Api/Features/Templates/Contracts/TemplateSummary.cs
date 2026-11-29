using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Features.Templates;

/// <summary>Stavka liste obrazaca (contracts/staff-api.md, „Obrazac (oblik)“, bez <c>mapping</c>).</summary>
public sealed record TemplateSummary(
    Guid Id,
    string Name,
    TemplateStatus Status,
    string? AnalyzerVersion,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int ProcessCount);
