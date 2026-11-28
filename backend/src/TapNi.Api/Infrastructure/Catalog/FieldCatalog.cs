using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace TapNi.Api.Infrastructure.Catalog;

public sealed record CatalogLabels(string Lat, string Cyr, string En);

public sealed record FieldTypeDefinition(string Type, bool IsMvp, CatalogLabels Labels, string? ValueKind, bool HasOptions);

public sealed record ProfileKeyValidation(
    string? Pattern, int? MinLength, int? MaxLength, decimal? Min, decimal? Max, string? Message);

public sealed record ProfileKeyOption(string Value, CatalogLabels Labels);

public sealed record ProfileKeyDefinition(
    string Key,
    string Group,
    string Type,
    CatalogLabels Labels,
    IReadOnlyList<string> Synonyms,
    ProfileKeyValidation? Validation,
    IReadOnlyList<ProfileKeyOption> Options);

public enum ProfileKeyKind
{
    Invalid,
    Standard,
    Custom,
}

/// <summary>
/// Učitan i proveren katalog polja (catalog/*.json); jedini izvor ključeva profila i tipova polja u API-ju.
/// Ne menja se dok API radi: nov ključ postaje vidljiv posle ponovnog pokretanja.
/// </summary>
public sealed partial class FieldCatalog
{
    public const string CustomPrefix = "custom.";

    private static readonly JsonSerializerOptions OutputJson = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private readonly byte[] _json;

    internal FieldCatalog(
        int version,
        IReadOnlyDictionary<string, FieldTypeDefinition> fieldTypes,
        IReadOnlyDictionary<string, ProfileKeyDefinition> profileKeys,
        JsonArray rawFieldTypes,
        JsonArray rawGroups,
        JsonArray rawProfileKeys)
    {
        Version = version;
        FieldTypes = fieldTypes;
        ProfileKeys = profileKeys;

        // Stavke se prenose onakve kakve su u izvornim fajlovima, bez prevođenja kroz modele.
        var document = new JsonObject
        {
            ["version"] = version,
            ["field_types"] = rawFieldTypes.DeepClone(),
            ["groups"] = rawGroups.DeepClone(),
            ["profile_keys"] = rawProfileKeys.DeepClone(),
        };
        _json = JsonSerializer.SerializeToUtf8Bytes(document, OutputJson);
    }

    public int Version { get; }

    public IReadOnlyDictionary<string, FieldTypeDefinition> FieldTypes { get; }

    public IReadOnlyDictionary<string, ProfileKeyDefinition> ProfileKeys { get; }

    /// <summary>Ceo katalog (tipovi, grupe, ključevi) kao UTF-8 JSON, u obliku iz izvornih fajlova.</summary>
    public ReadOnlyMemory<byte> Json => _json;

    /// <summary>
    /// Standardni ključ postoji u katalogu; prilagođeni ima oblik <c>custom.&lt;ustanova&gt;.&lt;polje&gt;</c>;
    /// sve ostalo je nevažeće (TAPNI_SPEC.md 4.3: ključevi polja dolaze samo iz kataloga).
    /// </summary>
    public ProfileKeyKind Classify(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return ProfileKeyKind.Invalid;
        }

        if (ProfileKeys.ContainsKey(key))
        {
            return ProfileKeyKind.Standard;
        }

        return CustomKeyRegex().IsMatch(key) ? ProfileKeyKind.Custom : ProfileKeyKind.Invalid;
    }

    public bool IsValidProfileKey(string? key) => Classify(key) != ProfileKeyKind.Invalid;

    [GeneratedRegex(@"^custom\.[a-z0-9][a-z0-9_]*\.[a-z0-9][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex CustomKeyRegex();
}
