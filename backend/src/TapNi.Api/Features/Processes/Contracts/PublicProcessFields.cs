namespace TapNi.Api.Features.Processes;

/// <summary>
/// Javna polja procesa (contracts/schemas/process-fields.schema.json): ustanova, naziv i polja, ništa više (spec
/// processes, „Javni pristup poljima procesa“).
/// </summary>
public sealed record PublicProcessFields(
    int V,
    Guid ProcessId,
    PublicInstitution Institution,
    string Name,
    IReadOnlyList<ProcessField> Fields);
