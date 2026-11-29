using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace TapNi.Api.Infrastructure.Analyzer;

public sealed class AnalyzerOptions
{
    public const string SectionName = "Analyzer";

    /// <summary>Adresa analizatora; u Compose-u <c>http://analyzer:8000</c>.</summary>
    public string BaseUrl { get; set; } = "http://localhost:8000";

    public int HealthTimeoutSeconds { get; set; } = 3;

    /// <summary>Koliko API čeka rezultat analize obrasca (<c>POST /analyze</c>) pre nego što javi da analizator ne radi.</summary>
    public int AnalyzeTimeoutSeconds { get; set; } = 30;

    /// <summary>Koliko API čeka popunjen dokument (<c>POST /fill</c>) pre nego što ga označi kao neuspeo.</summary>
    public int FillTimeoutSeconds { get; set; } = 20;
}

public sealed record AnalyzerStatus(bool Available, string? Version, int? CatalogKeys)
{
    public static AnalyzerStatus Unavailable { get; } = new(false, null, null);
}

/// <summary>
/// Tipizovan klijent analizatora obrazaca (contracts/analyzer-api.md): provera zdravlja (<c>GET /health</c>),
/// analiza praznog obrasca (<c>POST /analyze</c>) i popunjavanje dokumenta (<c>POST /fill</c>). Telo zahteva za popunjavanje nosi lične podatke, pa se ne loguje.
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

    /// <summary>
    /// <c>POST /analyze</c>: prazan obrazac → predlog mapiranja (<c>contracts/schemas/analysis-result.schema.json</c>)
    /// ili kod greške analizatora (<c>unsupported_file</c>, <c>file_too_large</c>, <c>unreadable_file</c>). Sve
    /// ostalo (nema odgovora, istekao rok, greška servera, odgovor koji nije rezultat) je <c>analyzer_unavailable</c>.
    /// </summary>
    public async Task<AnalyzerAnalysisResult> AnalyzeAsync(byte[] pdf, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.AnalyzeTimeoutSeconds));

        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(pdf);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(file, "file", "obrazac.pdf");

        try
        {
            using var response = await http.PostAsync("analyze", content, timeout.Token);
            var body = await response.Content.ReadAsByteArrayAsync(timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                if (ParseObject(body) is { } result && result["fields"] is JsonArray)
                {
                    return AnalyzerAnalysisResult.Analyzed(result);
                }

                logger.LogWarning("Analizator je vratio rezultat analize koji nije u očekivanom obliku.");
                return AnalyzerAnalysisResult.Failed(AnalyzerAnalysisResult.AnalyzerUnavailable);
            }

            var code = ParseObject(body)?["code"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
            if ((int)response.StatusCode is >= 400 and < 500 && code is not null && AnalyzerAnalysisResult.FileCodes.Contains(code))
            {
                return AnalyzerAnalysisResult.Failed(code);
            }

            logger.LogWarning("Analizator nije analizirao obrazac: status {StatusCode}, kod {Code}.", (int)response.StatusCode, code);
            return AnalyzerAnalysisResult.Failed(AnalyzerAnalysisResult.AnalyzerUnavailable);
        }
        catch (Exception ex) when ((ex is HttpRequestException or OperationCanceledException)
                                   && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Analizator nije dostupan za analizu ({Reason}).", ex.GetType().Name);
            return AnalyzerAnalysisResult.Failed(AnalyzerAnalysisResult.AnalyzerUnavailable);
        }
    }

    /// <summary>
    /// <c>POST /fill</c>: prazan obrazac i zahtev (<c>contracts/schemas/fill-request.schema.json</c>) → popunjen PDF ili
    /// kod greške. Nikad ne baca izuzetak zbog analizatora; nedostupan analizator je <c>analyzer_unavailable</c>.
    /// </summary>
    public async Task<AnalyzerFillResult> FillAsync(byte[] template, string requestJson, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.FillTimeoutSeconds));

        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(template);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(file, "file", "obrazac.pdf");
        content.Add(new StringContent(requestJson, Encoding.UTF8, "application/json"), "request");

        try
        {
            using var response = await http.PostAsync("fill", content, timeout.Token);
            var body = await response.Content.ReadAsByteArrayAsync(timeout.Token);
            if (response.IsSuccessStatusCode && body.AsSpan().StartsWith("%PDF-"u8))
            {
                return AnalyzerFillResult.Filled(body);
            }

            var code = ReadProblemCode(response, body);
            logger.LogWarning("Analizator nije popunio dokument: status {StatusCode}, kod {Code}.", (int)response.StatusCode, code);
            return AnalyzerFillResult.Failed(code);
        }
        catch (Exception ex) when ((ex is HttpRequestException or OperationCanceledException)
                                   && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Analizator nije dostupan za popunjavanje ({Reason}).", ex.GetType().Name);
            return AnalyzerFillResult.Failed(AnalyzerFillResult.AnalyzerUnavailable);
        }
    }

    /// <summary>Kod iz problema analizatora; ruta koje nema (404, 405, 501) znači da popunjavanje još ne radi.</summary>
    private static string ReadProblemCode(HttpResponseMessage response, byte[] body)
    {
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotImplemented)
        {
            return AnalyzerFillResult.AnalyzerUnavailable;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                   && document.RootElement.TryGetProperty("code", out var code)
                   && code.GetString() is { } value
                   && AnalyzerFillResult.KnownCodes.Contains(value)
                ? value
                : AnalyzerFillResult.FillFailed;
        }
        catch (JsonException)
        {
            return AnalyzerFillResult.FillFailed;
        }
    }

    private static JsonObject? ParseObject(byte[] body)
    {
        try
        {
            return JsonNode.Parse(body) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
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
