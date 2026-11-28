using System.Reflection;
using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Features.Health;

public sealed record ApiComponent(string Status, string Version, int CatalogKeys);

public sealed record DatabaseComponent(string Status);

public sealed record AnalyzerComponent(string Status, string? Version, int? CatalogKeys);

public sealed record HealthComponents(ApiComponent Api, DatabaseComponent Database, AnalyzerComponent Analyzer);

/// <param name="Status"><c>healthy</c> (sve radi), <c>degraded</c> (analizator ne radi) ili <c>unhealthy</c> (baza ne radi).</param>
public sealed record HealthReport(string Status, DateTimeOffset CheckedAt, HealthComponents Components);

/// <summary>
/// Javna provera zdravlja: API, baza i analizator se prijavljuju odvojeno (spec dev-environment).
/// Status 503 samo kad baza ne radi; nedostupan analizator ne obara API.
/// </summary>
public static class HealthEndpoints
{
    private static readonly TimeSpan DatabaseTimeout = TimeSpan.FromSeconds(3);

    public static string ApiVersion { get; } =
        (typeof(HealthEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
         ?? "0.0.0").Split('+')[0];

    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", GetHealthAsync)
            .AllowAnonymous()
            .WithTags("Health");

        return app;
    }

    private static async Task<IResult> GetHealthAsync(
        AppDbContext db,
        AnalyzerClient analyzer,
        FieldCatalog catalog,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var databaseTask = CanReachDatabaseAsync(db, cancellationToken);
        var analyzerTask = analyzer.GetStatusAsync(cancellationToken);
        await Task.WhenAll(databaseTask, analyzerTask);

        var databaseUp = await databaseTask;
        var analyzerStatus = await analyzerTask;
        var status = !databaseUp ? "unhealthy" : analyzerStatus.Available ? "healthy" : "degraded";

        var report = new HealthReport(
            status,
            timeProvider.GetUtcNow(),
            new HealthComponents(
                new ApiComponent("up", ApiVersion, catalog.ProfileKeys.Count),
                new DatabaseComponent(databaseUp ? "up" : "down"),
                new AnalyzerComponent(analyzerStatus.Available ? "up" : "down", analyzerStatus.Version, analyzerStatus.CatalogKeys)));

        return databaseUp
            ? TypedResults.Ok(report)
            : TypedResults.Json(report, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<bool> CanReachDatabaseAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DatabaseTimeout);
        try
        {
            return await db.Database.CanConnectAsync(timeout.Token);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
