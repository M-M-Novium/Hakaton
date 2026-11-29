namespace TapNi.Api.Features.Processes;

/// <summary>Proces sa poljima (iste kao javna ruta, contracts/schemas/field-descriptor.schema.json).</summary>
public sealed record ProcessDetail(
    Guid Id,
    string Name,
    IReadOnlyList<ProcessTemplateItem> Templates,
    int FieldCount,
    string QrText,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ProcessField> Fields);
