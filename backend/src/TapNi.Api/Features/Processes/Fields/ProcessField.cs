using System.Text.Json.Serialization;
using TapNi.Api.Infrastructure.Catalog;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// Jedno polje koje proces traži od korisnika (contracts/schemas/field-descriptor.schema.json).
/// <see cref="Validation"/> postoji samo za prilagođena polja; za standardne ključeve važe pravila iz kataloga.
/// </summary>
public sealed record ProcessField(
    string Key,
    string Type,
    string Label,
    bool Required,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FieldOption>? Options = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ProfileKeyValidation? Validation = null);
