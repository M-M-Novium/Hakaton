namespace TapNi.Api.Infrastructure.Catalog;

public sealed record ProfileKeyDefinition(
    string Key,
    string Group,
    string Type,
    CatalogLabels Labels,
    IReadOnlyList<string> Synonyms,
    ProfileKeyValidation? Validation,
    IReadOnlyList<ProfileKeyOption> Options);
