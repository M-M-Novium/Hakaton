namespace TapNi.Api.Features.Health;

public sealed record HealthComponents(ApiComponent Api, DatabaseComponent Database, AnalyzerComponent Analyzer);
