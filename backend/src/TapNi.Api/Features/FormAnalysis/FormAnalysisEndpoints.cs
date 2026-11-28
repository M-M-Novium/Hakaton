using Microsoft.AspNetCore.Http.HttpResults;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.FormAnalysis;

public sealed record AnalyzerStatusResponse(bool Available, string? Version, int? CatalogKeys);

/// <summary>Stanje analizatora za radnika (spec form-analysis). Sama analiza obrazaca stiže sa tokom C.</summary>
public static class FormAnalysisEndpoints
{
    public static IEndpointRouteBuilder MapFormAnalysisEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/form-analysis/status", GetStatusAsync)
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("FormAnalysis");

        return app;
    }

    private static async Task<Ok<AnalyzerStatusResponse>> GetStatusAsync(AnalyzerClient analyzer, CancellationToken cancellationToken)
    {
        var status = await analyzer.GetStatusAsync(cancellationToken);
        return TypedResults.Ok(new AnalyzerStatusResponse(status.Available, status.Version, status.CatalogKeys));
    }
}
