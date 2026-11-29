using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Pdf;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Vrednosti podneska za polja jednog mapiranja (contracts/analyzer-api.md, <c>POST /fill</c>): <c>value</c> iz odgovora
/// i <c>text</c> za ispis, isti kao <c>display_value</c> koji vidi radnik. Polja <c>ignored</c> i polja bez vrednosti
/// se izostavljaju; <c>auto</c> polje <c>current_date</c> dobija datum izrade dokumenta.
/// </summary>
public static class DocumentValues
{
    public const string CurrentDate = "current_date";

    /// <param name="mapping">Potvrđeno mapiranje obrasca (analysis-result).</param>
    /// <param name="institutionSlug">Oznaka ustanove, za ključeve ručnog unosa <c>custom.&lt;ustanova&gt;.&lt;slug&gt;</c>.</param>
    /// <param name="storedValues">Sačuvane vrednosti podneska (<c>{key, label, type, value, display_value?}</c>).</param>
    /// <param name="today">Datum izrade dokumenta (vreme Srbije).</param>
    public static IReadOnlyList<PdfFieldValue> For(JsonObject mapping, string institutionSlug, JsonArray storedValues, DateOnly today)
    {
        var byKey = storedValues
            .OfType<JsonObject>()
            .Where(entry => entry["key"] is JsonValue)
            .GroupBy(entry => (string)entry["key"]!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var values = new List<PdfFieldValue>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in (mapping["fields"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (ReadString(field, "id") is not { Length: > 0 } fieldId || !seen.Add(fieldId))
            {
                continue;
            }

            switch (ReadString(field, "source"))
            {
                case "auto" when ReadString(field, "auto_value") == CurrentDate:
                    values.Add(new PdfFieldValue(
                        fieldId,
                        today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        today.ToString("dd.MM.yyyy.", CultureInfo.InvariantCulture)));
                    break;
                case "profile" when ReadString(field, "profile_key") is { } profileKey:
                    AddStored(values, fieldId, byKey.GetValueOrDefault(profileKey));
                    break;
                case "manual" when ReadString(field, "field_slug") is { Length: > 0 } slug:
                    AddStored(values, fieldId, byKey.GetValueOrDefault($"{FieldCatalog.CustomPrefix}{institutionSlug}.{slug}"));
                    break;
            }
        }

        return values;
    }

    private static void AddStored(List<PdfFieldValue> values, string fieldId, JsonObject? entry)
    {
        if (entry?["value"] is not { } value)
        {
            return;
        }

        var text = ReadString(entry, "display_value") ?? Text(value);
        if (!string.IsNullOrEmpty(text))
        {
            values.Add(new PdfFieldValue(fieldId, value.DeepClone(), text));
        }
    }

    /// <summary>Ispis vrednosti bez <c>display_value</c>: tekst kakav jeste, broj sa decimalnim zarezom, niz kao lista.</summary>
    private static string Text(JsonNode value) =>
        value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.Number => value.ToJsonString().Replace('.', ','),
            JsonValueKind.True => "Da",
            JsonValueKind.False => "Ne",
            JsonValueKind.Array => string.Join(", ", value.AsArray().Select(item => item?.GetValueKind() == JsonValueKind.String
                ? item.GetValue<string>()
                : item?.ToJsonString())),
            _ => string.Empty,
        };

    private static string? ReadString(JsonObject node, string property) =>
        node[property] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
