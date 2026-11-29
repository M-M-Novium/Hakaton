using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Catalog;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Ono što se o podnesku čuva u bazi (TAPNI_SPEC.md 5.2): kod prijema se uz vrednosti zapamte i oznake i tipovi polja,
/// da radnik vidi tačno ono što je verifikovano, čak i ako se obrazac kasnije promeni. Oblik stavki je oblik iz
/// <c>GET /api/submissions/{id}</c> (contracts/staff-api.md), pa ruta samo vraća sačuvano.
/// </summary>
public static class SubmissionSnapshot
{
    /// <summary>Stavke <c>{key, label, type, value, display_value?}</c> po redosledu polja procesa.</summary>
    public static JsonArray Values(IReadOnlyList<ProcessField> fields, JsonObject values)
    {
        var entries = new JsonArray();
        foreach (var field in fields)
        {
            if (!values.TryGetPropertyValue(field.Key, out var value) || value is null)
            {
                continue;
            }

            var entry = new JsonObject
            {
                ["key"] = field.Key,
                ["label"] = field.Label,
                ["type"] = field.Type,
                ["value"] = value.DeepClone(),
            };
            if (DisplayValue(field, value) is { } display)
            {
                entry["display_value"] = display;
            }

            entries.Add(entry);
        }

        return entries;
    }

    /// <summary>Sporna polja <c>{key, label, reason}</c>, bez vrednosti.</summary>
    public static JsonArray Problems(IReadOnlyList<FieldProblem> problems, IReadOnlyList<ProcessField> fields, FieldCatalog catalog)
    {
        var labels = fields
            .GroupBy(field => field.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Label, StringComparer.Ordinal);

        return new JsonArray(problems.Select(problem => (JsonNode)new JsonObject
        {
            ["key"] = problem.Key,
            ["label"] = labels.GetValueOrDefault(problem.Key)
                ?? (catalog.ProfileKeys.TryGetValue(problem.Key, out var standard) ? standard.Labels.Lat : problem.Key),
            ["reason"] = problem.Reason,
        }).ToArray());
    }

    /// <summary>Ključ i razlog iz sačuvanih spornih polja (odgovor terminalu na ponovljeno slanje).</summary>
    public static IReadOnlyList<FieldProblem> ReadProblems(string? problems) =>
        ParseArray(problems)
            .OfType<JsonObject>()
            .Select(problem => new FieldProblem((string)problem["key"]!, (string)problem["reason"]!))
            .ToList();

    public static JsonArray ParseArray(string? json) =>
        string.IsNullOrEmpty(json) ? [] : JsonNode.Parse(json) as JsonArray ?? [];

    /// <summary>Prikaz kad se razlikuje od vrednosti: oznake opcija, da/ne, datum <c>dd.MM.yyyy.</c>.</summary>
    private static string? DisplayValue(ProcessField field, JsonNode value)
    {
        switch (value.GetValueKind())
        {
            case JsonValueKind.True:
                return "Da";
            case JsonValueKind.False:
                return "Ne";
            case JsonValueKind.Array:
                var labels = value.AsArray().Select(item => OptionLabel(field, item?.GetValue<string>())).ToList();
                return labels.All(label => label is not null) ? string.Join(", ", labels) : null;
            case JsonValueKind.String:
                var text = value.GetValue<string>();
                if (field.Type == "date"
                    && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    return date.ToString("dd.MM.yyyy.", CultureInfo.InvariantCulture);
                }

                return OptionLabel(field, text);
            default:
                return null;
        }
    }

    private static string? OptionLabel(ProcessField field, string? value) =>
        field.Options?.FirstOrDefault(option => string.Equals(option.Value, value, StringComparison.Ordinal))?.Label;
}
