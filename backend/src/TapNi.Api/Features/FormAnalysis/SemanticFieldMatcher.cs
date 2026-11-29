using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using TapNi.Api.Infrastructure.Catalog;

namespace TapNi.Api.Features.FormAnalysis;

public sealed class SemanticMatchingOptions
{
    public string Url { get; set; } = "";
    public string Model { get; set; } = "";
    public string ApiKey { get; set; } = "";
}

public sealed class SemanticFieldMatcher(
    FieldCatalog catalog,
    IHttpClientFactory clients,
    IOptions<SemanticMatchingOptions> options,
    ILogger<SemanticFieldMatcher> logger)
{
    private readonly ProfileKeyDefinition[] _keys = catalog.ProfileKeys.Values.ToArray();
    private readonly SemaphoreSlim _catalogLock = new(1);
    private double[][]? _catalogVectors;

    public async Task ApplyAsync(JsonObject analysis, IReadOnlySet<string> candidateIds, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Model)
            || !Uri.TryCreate(settings.Url, UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https")
            || analysis["fields"] is not JsonArray fields
            || _keys.Length == 0)
        {
            return;
        }

        var used = new HashSet<string>(StringComparer.Ordinal);
        var candidates = new List<(JsonObject Field, string Text)>();
        foreach (var field in fields.OfType<JsonObject>())
        {
            if ((string?)field["profile_key"] is { } key)
            {
                used.Add(key);
            }
            if ((string?)field["source"] != "manual" || (string?)field["id"] is not { } id
                || !candidateIds.Contains(id) || (string?)field["label"] is not { } label
                || (string?)field["type"] is "select" or "radio" or "multiselect" or "boolean")
            {
                continue;
            }
            var name = (string?)field["placement"]?["pdf_field_name"];
            var text = name?.Replace('_', ' ')?.Trim();
            candidates.Add((field, string.IsNullOrWhiteSpace(text) || text.Equals(label, StringComparison.OrdinalIgnoreCase)
                ? label : $"{label} / {text}"));
        }
        if (candidates.Count == 0)
        {
            return;
        }

        var texts = candidates.Select(candidate => candidate.Text).Distinct(StringComparer.Ordinal).ToArray();
        double[][] catalogVectors;
        double[][] queryVectors;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            using var client = clients.CreateClient(nameof(SemanticFieldMatcher));
            await _catalogLock.WaitAsync(timeout.Token);
            try
            {
                catalogVectors = _catalogVectors ??= await EmbedAsync(client, url, settings,
                    _keys.Select(key => string.Join(" / ", new[] { key.Labels.Lat, key.Labels.En }
                        .Concat(key.Synonyms).Distinct(StringComparer.Ordinal))).ToArray(), timeout.Token);
            }
            finally
            {
                _catalogLock.Release();
            }
            queryVectors = await EmbedAsync(client, url, settings, texts, timeout.Token);
            if (queryVectors[0].Length != catalogVectors[0].Length)
            {
                throw new InvalidDataException("Dimenzije embedding vektora se razlikuju.");
            }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested
            && error is HttpRequestException or OperationCanceledException or JsonException or IOException or InvalidDataException)
        {
            logger.LogWarning("Semantičko mapiranje nije dostupno ({Reason}).", error.GetType().Name);
            return;
        }

        var vectors = texts.Select((text, index) => (Text: text, Vector: queryVectors[index]))
            .ToDictionary(item => item.Text, item => item.Vector, StringComparer.Ordinal);
        var matches = new List<(JsonObject Field, ProfileKeyDefinition Key, double Score)>();
        foreach (var (field, text) in candidates)
        {
            var vector = vectors[text];
            var best = -1;
            var bestScore = double.NegativeInfinity;
            var runnerUp = double.NegativeInfinity;
            for (var index = 0; index < _keys.Length; index++)
            {
                var score = 0.0;
                for (var component = 0; component < vector.Length; component++)
                {
                    score += vector[component] * catalogVectors[index][component];
                }
                if (score > bestScore)
                {
                    runnerUp = bestScore;
                    bestScore = score;
                    best = index;
                }
                else
                {
                    runnerUp = Math.Max(runnerUp, score);
                }
            }
            if (bestScore > 0.80 && bestScore - runnerUp >= 0.05
                && IsCompatible((string?)field["type"], _keys[best].Type))
            {
                matches.Add((field, _keys[best], bestScore));
            }
        }

        foreach (var (field, key, _) in matches.OrderByDescending(match => match.Score))
        {
            if (used.Add(key.Key))
            {
                field["source"] = "profile";
                field["profile_key"] = key.Key;
                field["type"] = key.Type;
                field.Remove("field_slug");
            }
        }
    }

    private static bool IsCompatible(string? fieldType, string keyType) =>
        keyType is not ("select" or "radio" or "multiselect" or "boolean")
        && (fieldType == keyType || fieldType is "text" or "textarea");

    private static async Task<double[][]> EmbedAsync(
        HttpClient client, Uri url, SemanticMatchingOptions settings, string[] texts, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new { model = settings.Model, input = texts })
        };
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        }
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(cancellationToken);
        if (payload?.Data is not { } rows || rows.Length != texts.Length)
        {
            throw new InvalidDataException("Neispravan broj embedding vektora.");
        }

        var vectors = new double[texts.Length][];
        var dimensions = rows[0]?.Embedding?.Length ?? 0;
        foreach (var row in rows)
        {
            if (row?.Embedding is not { } vector || dimensions == 0 || vector.Length != dimensions
                || row.Index < 0 || row.Index >= vectors.Length || vectors[row.Index] is not null)
            {
                throw new InvalidDataException("Neispravan embedding vektor ili indeks.");
            }
            var norm = Math.Sqrt(vector.Sum(value => value * value));
            if (!double.IsFinite(norm) || norm == 0)
            {
                throw new InvalidDataException("Neispravna norma embedding vektora.");
            }
            vectors[row.Index] = Array.ConvertAll(vector, value => value / norm);
        }
        return vectors;
    }

    private sealed record EmbeddingResponse(EmbeddingRow?[]? Data);
    private sealed record EmbeddingRow(int Index, double[]? Embedding);
}
