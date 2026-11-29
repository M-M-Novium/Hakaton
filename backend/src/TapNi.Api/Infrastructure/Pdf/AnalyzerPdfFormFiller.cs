using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Analyzer;

namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>
/// Popunjavanje preko analizatora (<c>POST /fill</c>, contracts/analyzer-api.md; odluka tima 29.11.2026.).
/// Zahtev sastavlja prema contracts/schemas/fill-request.schema.json.
/// </summary>
public sealed class AnalyzerPdfFormFiller(AnalyzerClient analyzer) : IPdfFormFiller
{
    public async Task<PdfFillResult> FillAsync(PdfFillRequest request, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["v"] = 1,
            ["document_name"] = request.DocumentName,
            ["mapping"] = request.Mapping.DeepClone(),
            ["values"] = new JsonArray(request.Values.Select(value => (JsonNode)new JsonObject
            {
                ["field_id"] = value.FieldId,
                ["value"] = value.Value.DeepClone(),
                ["text"] = value.Text,
            }).ToArray()),
        };

        var result = await analyzer.FillAsync(request.Template, body.ToJsonString(), cancellationToken);
        return result.Succeeded ? PdfFillResult.Filled(result.File!) : PdfFillResult.Failed(result.ErrorCode!);
    }
}
