using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Pdf;

namespace TapNi.Api.Features.Templates;

/// <summary>
/// Pravila potvrđenog mapiranja (contracts/staff-api.md, „PUT /api/templates/{id}“; spec form-templates, „Pravila
/// potvrđenog mapiranja“). Mesta upisa se porede sa samim sačuvanim PDF-om (<see cref="PdfLayout"/>), ne sa onim što
/// tvrdi klijent. Za svako sporno polje vraća prvi prekršen uslov.
/// </summary>
public static partial class MappingRules
{
    public const int MaxFields = 500;

    private const int MaxIdLength = 50;
    private const int MaxLabelLength = 200;
    private const int MaxCustomKeyLength = 120;

    private static readonly HashSet<string> RootProperties = new(StringComparer.Ordinal)
    {
        "document_type", "document_name", "analyzer_version", "fields",
    };

    private static readonly HashSet<string> FieldProperties = new(StringComparer.Ordinal)
    {
        "id", "label", "type", "source", "profile_key", "field_slug", "required", "auto_value", "options", "placement",
    };

    /// <summary>Koren mapiranja ima oblik rezultata analize (bez provere pojedinačnih polja).</summary>
    public static bool HasDocumentShape(JsonObject mapping) =>
        mapping.All(property => RootProperties.Contains(property.Key))
        && ReadString(mapping, "document_type") is { } type && DocumentTypeRegex().IsMatch(type)
        && ReadString(mapping, "document_name") is { Length: > 0 and <= MaxLabelLength }
        && ReadString(mapping, "analyzer_version") is { Length: > 0 }
        && mapping["fields"] is JsonArray { Count: <= MaxFields } fields
        && fields.All(field => field is JsonObject);

    public static IReadOnlyList<MappingError> Validate(JsonObject mapping, FieldCatalog catalog, PdfLayout layout)
    {
        var errors = new List<MappingError>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var slugs = new HashSet<string>(StringComparer.Ordinal);
        var pdfFields = new HashSet<string>(StringComparer.Ordinal);
        var fields = (JsonArray)mapping["fields"]!;

        for (var index = 0; index < fields.Count; index++)
        {
            var field = (JsonObject)fields[index]!;
            var id = ReadString(field, "id");
            var fieldId = string.IsNullOrEmpty(id) ? $"#{index + 1}" : id;
            if (Check(field, id, ids, slugs, pdfFields, catalog, layout) is { } reason)
            {
                errors.Add(new MappingError(fieldId, reason, MappingReasons.Messages[reason]));
            }
        }

        return errors;
    }

    private static string? Check(
        JsonObject field,
        string? id,
        HashSet<string> ids,
        HashSet<string> slugs,
        HashSet<string> pdfFields,
        FieldCatalog catalog,
        PdfLayout layout)
    {
        if (id is not { Length: > 0 and <= MaxIdLength } || !field.All(property => FieldProperties.Contains(property.Key)))
        {
            return MappingReasons.InvalidField;
        }

        if (!ids.Add(id))
        {
            return MappingReasons.DuplicateId;
        }

        if (ReadString(field, "label") is not { Length: > 0 and <= MaxLabelLength })
        {
            return MappingReasons.LabelMissing;
        }

        var source = ReadString(field, "source");
        if (source is not ("profile" or "manual" or "ignored" or "auto"))
        {
            return MappingReasons.InvalidSource;
        }

        return CheckSource(field, source, slugs, catalog) ?? CheckPlacement(field, pdfFields, layout);
    }

    private static string? CheckSource(JsonObject field, string source, HashSet<string> slugs, FieldCatalog catalog)
    {
        var type = ReadString(field, "type");
        var autoValue = field["auto_value"];
        if (source == "auto")
        {
            // Datum izrade dokumenta upisuje server; obaveznost se za takvo polje ne određuje.
            return type == "date" && ReadString(field, "auto_value") == "current_date" ? CheckNoProfileKey(field) : MappingReasons.InvalidAuto;
        }

        if (autoValue is not null)
        {
            return MappingReasons.InvalidAuto;
        }

        if (source == "ignored")
        {
            return CheckNoProfileKey(field);
        }

        if (type is null || !catalog.FieldTypes.TryGetValue(type, out var fieldType) || !fieldType.IsMvp)
        {
            return MappingReasons.UnsupportedType;
        }

        if (source == "profile")
        {
            if (!catalog.ProfileKeys.TryGetValue(ReadString(field, "profile_key") ?? string.Empty, out var profileKey))
            {
                return MappingReasons.UnknownProfileKey;
            }

            if (profileKey.Type != type)
            {
                return MappingReasons.TypeMismatch;
            }
        }
        else
        {
            if (CheckNoProfileKey(field) is { } reason)
            {
                return reason;
            }

            var slug = ReadString(field, "field_slug");
            if (slug is null || !FieldSlugRegex().IsMatch(slug)
                || $"{FieldCatalog.CustomPrefix}x.{slug}".Length > MaxCustomKeyLength)
            {
                return MappingReasons.FieldSlugMissing;
            }

            if (!slugs.Add(slug))
            {
                return MappingReasons.DuplicateFieldSlug;
            }
        }

        if (field["required"] is not JsonValue required || !required.TryGetValue<bool>(out _))
        {
            return MappingReasons.RequiredUndetermined;
        }

        return CheckOptions(field, fieldType.HasOptions, source);
    }

    /// <summary>
    /// Polje izbora ručnog unosa mora imati opcije; polje iz profila ih sme izostaviti (opcije daje katalog). Polje
    /// koje nije izbor nema opcije.
    /// </summary>
    private static string? CheckOptions(JsonObject field, bool hasOptions, string source)
    {
        var options = field["options"];
        if (!hasOptions)
        {
            return options is null or JsonArray { Count: 0 } ? null : MappingReasons.OptionsNotAllowed;
        }

        if (options is null && source == "profile")
        {
            return null;
        }

        if (options is not JsonArray { Count: > 0 } array)
        {
            return MappingReasons.OptionsMissing;
        }

        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (var option in array)
        {
            if (option is not JsonObject item
                || ReadString(item, "value") is not { Length: > 0 } value
                || ReadString(item, "label") is not { Length: > 0 }
                || !values.Add(value))
            {
                return MappingReasons.OptionsMissing;
            }
        }

        return null;
    }

    private static string? CheckNoProfileKey(JsonObject field) =>
        field["profile_key"] is null ? null : MappingReasons.ProfileKeyNotAllowed;

    private static string? CheckPlacement(JsonObject field, HashSet<string> pdfFields, PdfLayout layout)
    {
        if (field["placement"] is not JsonObject placement)
        {
            return MappingReasons.InvalidPlacement;
        }

        if (placement.ContainsKey("pdf_field_name"))
        {
            if (placement.Count != 1 || ReadString(placement, "pdf_field_name") is not { Length: > 0 } name)
            {
                return MappingReasons.InvalidPlacement;
            }

            if (!layout.FieldNames.Contains(name))
            {
                return MappingReasons.PdfFieldMissing;
            }

            return pdfFields.Add(name) ? null : MappingReasons.DuplicatePdfField;
        }

        // Običan PDF: stranica i pravougaonik (kao i delovi i mesta opcija) moraju biti unutar te stranice.
        if (!placement.All(property => property.Key is "page" or "rect" or "segments")
            || placement["page"] is not JsonValue pageValue || !pageValue.TryGetValue<int>(out var page)
            || ReadRect(placement["rect"]) is not { } rect)
        {
            return MappingReasons.InvalidPlacement;
        }

        if (page < 0 || page >= layout.Pages.Count)
        {
            return MappingReasons.PlacementOutsidePage;
        }

        var size = layout.Pages[page];
        var rects = new List<double[]> { rect };
        if (placement["segments"] is { } segments)
        {
            if (segments is not JsonArray { Count: >= 2 } segmentArray)
            {
                return MappingReasons.InvalidPlacement;
            }

            foreach (var segment in segmentArray)
            {
                if (ReadRect(segment) is not { } segmentRect)
                {
                    return MappingReasons.InvalidPlacement;
                }

                rects.Add(segmentRect);
            }
        }

        foreach (var option in field["options"] as JsonArray ?? [])
        {
            if (option is JsonObject item && item["rect"] is { } optionRect)
            {
                if (ReadRect(optionRect) is not { } parsed)
                {
                    return MappingReasons.InvalidPlacement;
                }

                rects.Add(parsed);
            }
        }

        return rects.All(r => r[0] >= 0 && r[1] >= 0 && r[2] <= size.Width && r[3] <= size.Height)
            ? null
            : MappingReasons.PlacementOutsidePage;
    }

    /// <summary><c>[x0, y0, x1, y1]</c> sa x0 &lt; x1 i y0 &lt; y1, ili <c>null</c>.</summary>
    private static double[]? ReadRect(JsonNode? node)
    {
        if (node is not JsonArray { Count: 4 } array)
        {
            return null;
        }

        var rect = new double[4];
        for (var i = 0; i < 4; i++)
        {
            if (array[i] is not JsonValue value || !value.TryGetValue<double>(out rect[i]) || !double.IsFinite(rect[i]))
            {
                return null;
            }
        }

        return rect[0] < rect[2] && rect[1] < rect[3] ? rect : null;
    }

    private static string? ReadString(JsonObject node, string property) =>
        node[property] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    [GeneratedRegex("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex FieldSlugRegex();

    [GeneratedRegex("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex DocumentTypeRegex();
}
