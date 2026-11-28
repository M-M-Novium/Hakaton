namespace TapNi.Api.Features.Health;

/// <param name="Status"><c>healthy</c> (sve radi), <c>degraded</c> (analizator ne radi) ili <c>unhealthy</c> (baza ne radi).</param>
public sealed record HealthReport(string Status, DateTimeOffset CheckedAt, HealthComponents Components);
