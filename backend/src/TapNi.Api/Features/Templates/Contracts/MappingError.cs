namespace TapNi.Api.Features.Templates;

/// <summary>
/// Sporno polje mapiranja (<c>422 invalid_mapping</c>): <see cref="Reason"/> je kod iz contracts/staff-api.md,
/// <see cref="Message"/> isto objašnjenje rečima za radnika.
/// </summary>
public sealed record MappingError(string FieldId, string Reason, string Message);
