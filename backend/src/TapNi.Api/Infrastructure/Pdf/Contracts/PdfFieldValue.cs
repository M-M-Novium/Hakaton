using System.Text.Json.Nodes;

namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>
/// Vrednost za jedno polje mapiranja (<c>fields[].id</c>): <see cref="Value"/> u obliku iz odgovora korisnika i
/// <see cref="Text"/> za ispis (contracts/analyzer-api.md, <c>POST /fill</c>).
/// </summary>
public sealed record PdfFieldValue(string FieldId, JsonNode Value, string Text);
