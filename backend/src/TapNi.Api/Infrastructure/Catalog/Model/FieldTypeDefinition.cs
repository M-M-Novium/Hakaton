namespace TapNi.Api.Infrastructure.Catalog;

public sealed record FieldTypeDefinition(string Type, bool IsMvp, CatalogLabels Labels, string? ValueKind, bool HasOptions);
