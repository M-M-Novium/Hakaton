using System.Text.Json.Nodes;

namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>Prazan obrazac, njegovo potvrđeno mapiranje i vrednosti podneska vezane za polja mapiranja.</summary>
public sealed record PdfFillRequest(byte[] Template, string DocumentName, JsonObject Mapping, IReadOnlyList<PdfFieldValue> Values);
