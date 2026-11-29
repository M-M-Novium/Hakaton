using System.Text.Json;
using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Catalog;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// Polja procesa se računaju iz potvrđenih mapiranja njegovih obrazaca pri svakom čitanju (design.md mvp-flow-a,
/// odluka 2): unija po ključu, <c>required</c> je logičko ILI, a oznaka, tip i opcije dolaze iz prvog obrasca (po
/// redosledu u procesu) u kojem se polje javlja. Polja <c>ignored</c> se preskaču, a ručni unos dobija ključ
/// <c>custom.&lt;ustanova&gt;.&lt;field_slug&gt;</c>.
/// </summary>
/// <remarks>
/// Ovu funkciju koriste javna polja procesa, procesi i obrasci radnika i verifikacija podnesaka.
/// </remarks>
public static class ProcessFields
{
    /// <param name="institutionSlug">Oznaka ustanove procesa (deo prilagođenih ključeva).</param>
    /// <param name="confirmedMappings">Mapiranja potvrđenih obrazaca procesa, po redosledu u procesu (analysis-result JSON).</param>
    /// <param name="catalog">Katalog, za opcije standardnih ključeva kad ih mapiranje ne navodi.</param>
    public static IReadOnlyList<ProcessField> Compute(
        string institutionSlug, IEnumerable<string?> confirmedMappings, FieldCatalog catalog)
    {
        var fields = new List<ProcessField>();
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var mapping in confirmedMappings)
        {
            foreach (var field in ReadMappingFields(mapping))
            {
                if (ToProcessField(field, institutionSlug, catalog) is not { } candidate)
                {
                    continue;
                }

                if (positions.TryGetValue(candidate.Key, out var position))
                {
                    if (candidate.Required && !fields[position].Required)
                    {
                        fields[position] = fields[position] with { Required = true };
                    }

                    continue;
                }

                positions[candidate.Key] = fields.Count;
                fields.Add(candidate);
            }
        }

        return fields;
    }

    /// <summary>
    /// Ključevi koji se u mapiranjima javljaju sa dva ili više različitih tipova (spec processes, „Isti ključ ne sme
    /// imati dva tipa“), redom prvog pojavljivanja.
    /// </summary>
    public static IReadOnlyList<string> FindTypeConflicts(
        string institutionSlug, IEnumerable<string?> confirmedMappings, FieldCatalog catalog)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);
        var conflicts = new List<string>();
        foreach (var mapping in confirmedMappings)
        {
            foreach (var field in ReadMappingFields(mapping))
            {
                if (ToProcessField(field, institutionSlug, catalog) is not { } candidate)
                {
                    continue;
                }

                if (!types.TryAdd(candidate.Key, candidate.Type)
                    && types[candidate.Key] != candidate.Type
                    && !conflicts.Contains(candidate.Key))
                {
                    conflicts.Add(candidate.Key);
                }
            }
        }

        return conflicts;
    }

    private static IEnumerable<JsonObject> ReadMappingFields(string? mapping)
    {
        if (string.IsNullOrWhiteSpace(mapping))
        {
            return [];
        }

        try
        {
            return JsonNode.Parse(mapping)?["fields"] is JsonArray array
                ? array.OfType<JsonObject>().ToList()
                : [];
        }
        catch (JsonException)
        {
            // Mapiranje koje nije JSON ne daje polja; server ga ne bi potvrdio.
            return [];
        }
    }

    private static ProcessField? ToProcessField(JsonObject field, string institutionSlug, FieldCatalog catalog)
    {
        var key = ReadString(field, "source") switch
        {
            "profile" => ReadString(field, "profile_key"),
            "manual" when ReadString(field, "field_slug") is { Length: > 0 } slug => $"{FieldCatalog.CustomPrefix}{institutionSlug}.{slug}",
            _ => null,
        };

        if (key is null || !catalog.IsValidProfileKey(key)
            || ReadString(field, "type") is not { Length: > 0 } type
            || ReadString(field, "label") is not { Length: > 0 } label)
        {
            return null;
        }

        var required = field["required"] is JsonValue requiredValue && requiredValue.TryGetValue<bool>(out var flag) && flag;
        var options = ReadOptions(field["options"]);
        if (options is null && catalog.ProfileKeys.TryGetValue(key, out var standard) && standard.Options.Count > 0)
        {
            options = standard.Options.Select(option => new FieldOption(option.Value, option.Labels.Lat)).ToList();
        }

        return new ProcessField(key, type, label, required, options);
    }

    private static List<FieldOption>? ReadOptions(JsonNode? node)
    {
        if (node is not JsonArray array)
        {
            return null;
        }

        var options = array.OfType<JsonObject>()
            .Select(option => (Value: ReadString(option, "value"), Label: ReadString(option, "label")))
            .Where(option => !string.IsNullOrEmpty(option.Value) && !string.IsNullOrEmpty(option.Label))
            .Select(option => new FieldOption(option.Value!, option.Label!))
            .ToList();
        return options.Count > 0 ? options : null;
    }

    private static string? ReadString(JsonObject node, string property) =>
        node[property] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
