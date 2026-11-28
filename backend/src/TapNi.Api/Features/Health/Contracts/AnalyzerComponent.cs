namespace TapNi.Api.Features.Health;

public sealed record AnalyzerComponent(string Status, string? Version, int? CatalogKeys);
