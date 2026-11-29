using Microsoft.AspNetCore.Http.HttpResults;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.FormAnalysis;

public sealed record AnalyzerStatusResponse(bool Available, string? Version, int? CatalogKeys);

/// <summary>Stanje analizatora i predlog mapiranja praznog obrasca za radnika.</summary>
public static class FormAnalysisEndpoints
{
    public static IEndpointRouteBuilder MapFormAnalysisEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/form-analysis/status", GetStatusAsync)
            .RequireAuthorization(AuthPolicies.Clerk)
            .WithTags("FormAnalysis");

        app.MapPost("/api/form-analysis/analyze", AnalyzeAsync)
            .RequireAuthorization(AuthPolicies.Clerk)
            .Accepts<IFormFile>("multipart/form-data")
            .WithTags("FormAnalysis");

        return app;
    }

    private static async Task<Ok<AnalyzerStatusResponse>> GetStatusAsync(AnalyzerClient analyzer, CancellationToken cancellationToken)
    {
        var status = await analyzer.GetStatusAsync(cancellationToken);
        return TypedResults.Ok(new AnalyzerStatusResponse(status.Available, status.Version, status.CatalogKeys));
    }

    private static async Task<IResult> AnalyzeAsync(
        HttpRequest request, AnalyzerClient analyzer, SemanticFieldMatcher matcher, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return Problem(400, "invalid_request", "Pošaljite PDF u polju 'file'.");
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return Problem(400, "invalid_request", "Neispravan obrazac zahteva.");
        }
        if (form.Files.Count != 1 || form.Files.GetFile("file") is not { Length: > 0 } file)
        {
            return Problem(400, "invalid_request", "Pošaljite jedan PDF u polju 'file'.");
        }
        if (file.Length > 10 * 1024 * 1024)
        {
            return Problem(413, "file_too_large", "PDF je veći od 10 MiB.");
        }

        await using var pdf = file.OpenReadStream();
        var analysis = await analyzer.AnalyzeAsync(pdf, Path.GetFileName(file.FileName), cancellationToken);
        if (analysis is null)
        {
            return Problem(502, "analyzer_unavailable", "Analizator obrasca nije dostupan.");
        }
        if (analysis.StatusCode is >= 200 and < 300)
        {
            await matcher.ApplyAsync(analysis.Body, analysis.SemanticCandidates, cancellationToken);
            return Results.Json(analysis.Body, statusCode: analysis.StatusCode);
        }
        return Results.Json(analysis.Body, statusCode: analysis.StatusCode, contentType: "application/problem+json");
    }

    private static IResult Problem(int statusCode, string code, string title) =>
        TypedResults.Problem(statusCode: statusCode, title: title, extensions: new Dictionary<string, object?> { ["code"] = code });
}
