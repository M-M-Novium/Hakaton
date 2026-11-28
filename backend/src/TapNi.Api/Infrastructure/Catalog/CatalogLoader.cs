using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TapNi.Api.Infrastructure.Catalog;

/// <summary>
/// Čita catalog/field-types.json i catalog/profile-keys.json i proverava pravila koja JSON šema
/// (catalog/catalog.schema.json) ne može da izrazi: jedinstvenost, postojanje tipa i grupe, opcije, regex.
/// Sve greške se skupljaju i prijavljuju zajedno, sa imenom spornog ključa.
/// </summary>
public static partial class CatalogLoader
{
    public const string FieldTypesFileName = "field-types.json";
    public const string ProfileKeysFileName = "profile-keys.json";
    public const int SupportedVersion = 1;

    private static readonly JsonSerializerOptions DtoJson = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private static readonly CatalogLabels EmptyLabels = new(string.Empty, string.Empty, string.Empty);

    public static FieldCatalog Load(string directory)
    {
        var errors = new List<string>();

        var fieldTypesNode = ReadFile(directory, FieldTypesFileName, errors);
        var profileKeysNode = ReadFile(directory, ProfileKeysFileName, errors);
        var fieldTypesFile = Deserialize<FieldTypesFileDto>(fieldTypesNode, FieldTypesFileName, errors);
        var profileKeysFile = Deserialize<ProfileKeysFileDto>(profileKeysNode, ProfileKeysFileName, errors);
        if (fieldTypesFile is null || profileKeysFile is null)
        {
            throw new CatalogValidationException(directory, errors);
        }

        CheckVersion(fieldTypesFile.Version, FieldTypesFileName, errors);
        CheckVersion(profileKeysFile.Version, ProfileKeysFileName, errors);
        var fieldTypes = ValidateFieldTypes(fieldTypesFile.FieldTypes, errors);
        var groups = ValidateGroups(profileKeysFile.Groups, errors);
        var profileKeys = ValidateProfileKeys(profileKeysFile.ProfileKeys, fieldTypes, groups, errors);

        if (errors.Count > 0)
        {
            throw new CatalogValidationException(directory, errors);
        }

        return new FieldCatalog(
            SupportedVersion,
            fieldTypes,
            profileKeys,
            fieldTypesNode!["field_types"]!.AsArray(),
            profileKeysNode!["groups"]!.AsArray(),
            profileKeysNode["profile_keys"]!.AsArray());
    }

    private static JsonNode? ReadFile(string directory, string fileName, List<string> errors)
    {
        var path = Path.Combine(directory, fileName);
        if (!File.Exists(path))
        {
            errors.Add($"Fajl '{fileName}' ne postoji u '{directory}'.");
            return null;
        }

        try
        {
            var node = JsonNode.Parse(File.ReadAllText(path));
            if (node is not JsonObject)
            {
                errors.Add($"Fajl '{fileName}' mora da sadrži JSON objekat.");
                return null;
            }

            return node;
        }
        catch (JsonException ex)
        {
            errors.Add($"Fajl '{fileName}' nije ispravan JSON: {ex.Message}");
            return null;
        }
    }

    private static T? Deserialize<T>(JsonNode? node, string fileName, List<string> errors)
        where T : class
    {
        if (node is null)
        {
            return null;
        }

        try
        {
            return node.Deserialize<T>(DtoJson) ?? throw new JsonException("sadržaj je prazan");
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            errors.Add($"Fajl '{fileName}' nije u očekivanom obliku: {ex.Message}");
            return null;
        }
    }

    private static void CheckVersion(int version, string fileName, List<string> errors)
    {
        if (version != SupportedVersion)
        {
            errors.Add($"Fajl '{fileName}' ima nepodržanu verziju {version} (očekuje se {SupportedVersion}).");
        }
    }

    private static Dictionary<string, FieldTypeDefinition> ValidateFieldTypes(List<FieldTypeDto?>? items, List<string> errors)
    {
        var result = new Dictionary<string, FieldTypeDefinition>(StringComparer.Ordinal);
        if (items is null || items.Count == 0)
        {
            errors.Add($"Fajl '{FieldTypesFileName}' nema nijedan tip polja (field_types).");
            return result;
        }

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var type = item?.Type?.Trim();
            if (item is null || string.IsNullOrEmpty(type))
            {
                errors.Add($"Tip polja na poziciji {i + 1} nema naziv (type).");
                continue;
            }

            if (item.Status is not ("mvp" or "later"))
            {
                errors.Add($"Tip polja '{type}' ima nepoznat status '{item.Status}' (dozvoljeno: mvp, later).");
            }

            var labels = ToLabels(item.Labels);
            if (labels is null)
            {
                errors.Add($"Tip polja '{type}' nema sve oznake (lat, cyr, en).");
            }

            var definition = new FieldTypeDefinition(type, item.Status == "mvp", labels ?? EmptyLabels, item.Value, item.HasOptions ?? false);
            if (!result.TryAdd(type, definition))
            {
                errors.Add($"Tip polja '{type}' se ponavlja.");
            }
        }

        return result;
    }

    private static HashSet<string> ValidateGroups(List<GroupDto?>? items, List<string> errors)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (items is null || items.Count == 0)
        {
            errors.Add($"Fajl '{ProfileKeysFileName}' nema nijednu grupu (groups).");
            return result;
        }

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var id = item?.Id?.Trim();
            if (item is null || string.IsNullOrEmpty(id))
            {
                errors.Add($"Grupa na poziciji {i + 1} nema id.");
                continue;
            }

            if (ToLabels(item.Labels) is null)
            {
                errors.Add($"Grupa '{id}' nema sve oznake (lat, cyr, en).");
            }

            if (!result.Add(id))
            {
                errors.Add($"Grupa '{id}' se ponavlja.");
            }
        }

        return result;
    }

    private static Dictionary<string, ProfileKeyDefinition> ValidateProfileKeys(
        List<ProfileKeyDto?>? items,
        IReadOnlyDictionary<string, FieldTypeDefinition> fieldTypes,
        HashSet<string> groups,
        List<string> errors)
    {
        var result = new Dictionary<string, ProfileKeyDefinition>(StringComparer.Ordinal);
        if (items is null || items.Count == 0)
        {
            errors.Add($"Fajl '{ProfileKeysFileName}' nema nijedan ključ (profile_keys).");
            return result;
        }

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var key = item?.Key?.Trim();
            if (item is null || string.IsNullOrEmpty(key))
            {
                errors.Add($"Ključ na poziciji {i + 1} nema ime (key).");
                continue;
            }

            var group = key.Split('.')[0];
            if (key.StartsWith(FieldCatalog.CustomPrefix, StringComparison.Ordinal))
            {
                errors.Add($"Ključ '{key}' koristi prefiks 'custom.' koji je rezervisan za polja ustanove.");
            }
            else if (!KeyFormatRegex().IsMatch(key))
            {
                errors.Add($"Ključ '{key}' nije u obliku grupa.polje (mala slova, cifre i _).");
            }
            else if (!groups.Contains(group))
            {
                errors.Add($"Ključ '{key}' pripada nepoznatoj grupi '{group}'.");
            }

            var type = item.Type?.Trim() ?? string.Empty;
            if (!fieldTypes.TryGetValue(type, out var fieldType))
            {
                errors.Add($"Ključ '{key}' ima nepoznat tip '{type}'.");
            }

            var labels = ToLabels(item.Labels);
            if (labels is null)
            {
                errors.Add($"Ključ '{key}' nema sve oznake (lat, cyr, en).");
            }

            var synonyms = (item.Synonyms ?? [])
                .Where(synonym => !string.IsNullOrWhiteSpace(synonym))
                .Select(synonym => synonym!.Trim())
                .ToList();
            if (synonyms.Count == 0)
            {
                errors.Add($"Ključ '{key}' nema nijedan sinonim.");
            }

            var options = ValidateOptions(key, item.Options, fieldType, errors);
            ValidateRule(key, item.Validation, errors);

            var definition = new ProfileKeyDefinition(
                key, group, type, labels ?? EmptyLabels, synonyms, ToValidation(item.Validation), options);
            if (!result.TryAdd(key, definition))
            {
                errors.Add($"Ključ '{key}' se ponavlja.");
            }
        }

        return result;
    }

    private static List<ProfileKeyOption> ValidateOptions(
        string key, List<OptionDto?>? items, FieldTypeDefinition? fieldType, List<string> errors)
    {
        var options = new List<ProfileKeyOption>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items ?? [])
        {
            var value = item?.Value?.Trim();
            var labels = ToLabels(item?.Labels);
            if (string.IsNullOrEmpty(value) || labels is null)
            {
                errors.Add($"Ključ '{key}' ima opciju bez vrednosti ili bez svih oznaka.");
                continue;
            }

            if (!seen.Add(value))
            {
                errors.Add($"Ključ '{key}' navodi opciju '{value}' više puta.");
            }

            options.Add(new ProfileKeyOption(value, labels));
        }

        if (fieldType is { HasOptions: true } && options.Count == 0)
        {
            errors.Add($"Ključ '{key}' je tipa '{fieldType.Type}' i mora da navede opcije.");
        }
        else if (fieldType is { HasOptions: false } && options.Count > 0)
        {
            errors.Add($"Ključ '{key}' je tipa '{fieldType.Type}' koji nema opcije, a navodi ih.");
        }

        return options;
    }

    private static void ValidateRule(string key, ValidationDto? rule, List<string> errors)
    {
        if (rule is null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(rule.Pattern))
        {
            try
            {
                _ = new Regex(rule.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            }
            catch (ArgumentException ex)
            {
                errors.Add($"Ključ '{key}' ima neispravan regularni izraz: {ex.Message}");
            }
        }

        if (rule.MinLength > rule.MaxLength)
        {
            errors.Add($"Ključ '{key}': min_length je veći od max_length.");
        }

        if (rule.Min > rule.Max)
        {
            errors.Add($"Ključ '{key}': min je veći od max.");
        }
    }

    private static CatalogLabels? ToLabels(LabelsDto? labels)
    {
        if (labels is null
            || string.IsNullOrWhiteSpace(labels.Lat)
            || string.IsNullOrWhiteSpace(labels.Cyr)
            || string.IsNullOrWhiteSpace(labels.En))
        {
            return null;
        }

        return new CatalogLabels(labels.Lat.Trim(), labels.Cyr.Trim(), labels.En.Trim());
    }

    private static ProfileKeyValidation? ToValidation(ValidationDto? rule) =>
        rule is null ? null : new ProfileKeyValidation(rule.Pattern, rule.MinLength, rule.MaxLength, rule.Min, rule.Max, rule.Message);

    [GeneratedRegex(@"^[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyFormatRegex();

    internal sealed record FieldTypesFileDto(int Version, List<FieldTypeDto?>? FieldTypes);

    internal sealed record FieldTypeDto(
        string? Type, string? Status, LabelsDto? Labels, string? Value, bool? HasOptions, string? Description);

    internal sealed record LabelsDto(string? Lat, string? Cyr, string? En);

    internal sealed record ProfileKeysFileDto(int Version, List<GroupDto?>? Groups, List<ProfileKeyDto?>? ProfileKeys);

    internal sealed record GroupDto(string? Id, LabelsDto? Labels);

    internal sealed record ProfileKeyDto(
        string? Key,
        string? Type,
        LabelsDto? Labels,
        List<string?>? Synonyms,
        ValidationDto? Validation,
        List<OptionDto?>? Options);

    internal sealed record ValidationDto(
        string? Pattern, int? MinLength, int? MaxLength, decimal? Min, decimal? Max, string? Message);

    internal sealed record OptionDto(string? Value, LabelsDto? Labels);
}
