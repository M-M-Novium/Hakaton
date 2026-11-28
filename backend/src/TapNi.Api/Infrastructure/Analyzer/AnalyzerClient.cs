using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace TapNi.Api.Infrastructure.Analyzer;

public sealed class AnalyzerOptions
{
    public const string SectionName = "Analyzer";

    /// <summary>Adresa analizatora; u Compose-u <c>http://analyzer:8000</c>.</summary>
    public string BaseUrl { get; set; } = "http://localhost:8000";

    public int HealthTimeoutSeconds { get; set; } = 3;
}

public sealed record AnalyzerStatus(bool Available, string? Version, int? CatalogKeys)
{
    public static AnalyzerStatus Unavailable { get; } = new(false, null, null);
}

/// <summary>
/// Tipizovan klijent analizatora obrazaca (design.md, odluka 6). Analizatoru se šalju samo prazni obrasci;
/// u ovoj promeni klijent zna samo za proveru zdravlja (<c>GET /health</c>).
/// </summary>
public sealed class AnalyzerClient(HttpClient http, IOptions<AnalyzerOptions> options, ILogger<AnalyzerClient> logger)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public async Task<AnalyzerStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.HealthTimeoutSeconds));

        try
        {
            using var response = await http.GetAsync("health", timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Analizator na proveru zdravlja odgovara statusom {StatusCode}.", (int)response.StatusCode);
                return AnalyzerStatus.Unavailable;
            }

            var health = await response.Content.ReadFromJsonAsync<AnalyzerHealthResponse>(Json, timeout.Token);
            return new AnalyzerStatus(true, health?.Version, health?.CatalogKeys);
        }
        catch (Exception ex) when ((ex is HttpRequestException or OperationCanceledException or JsonException)
                                   && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Analizator nije dostupan ({Reason}).", ex.GetType().Name);
            return AnalyzerStatus.Unavailable;
        }
    }

    private sealed record AnalyzerHealthResponse(string? Status, string? Version, int? CatalogKeys);
}

public static class AnalyzerServiceCollectionExtensions
{
    public static IServiceCollection AddAnalyzerClient(this IServiceCollection services)
    {
        services.AddOptions<AnalyzerOptions>().BindConfiguration(AnalyzerOptions.SectionName);
        services.AddHttpClient<AnalyzerClient>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<AnalyzerOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        return services;
    }
}
