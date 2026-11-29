namespace TapNi.Api.Features.Processes;

/// <summary>Ponuđena opcija polja izbora; u odgovoru korisnika putuje <see cref="Value"/>.</summary>
public sealed record FieldOption(string Value, string Label);
