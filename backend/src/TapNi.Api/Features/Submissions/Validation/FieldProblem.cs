namespace TapNi.Api.Features.Submissions;

/// <summary>Sporno polje: samo ključ i razlog, nikad vrednost (contracts/terminal-api.md, kod <c>invalid_submission</c>).</summary>
public sealed record FieldProblem(string Key, string Reason);
