using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Jedan poziv <c>POST /fill</c> kako ga vidi analizator: delovi <c>file</c> i <c>request</c> (contracts/analyzer-api.md).</summary>
public sealed record FillCall(byte[] File, MediaTypeHeaderValue? FileContentType, JsonObject Request, MediaTypeHeaderValue? RequestContentType)
{
    public static async Task<FillCall> ReadAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var multipart = Assert.IsType<MultipartFormDataContent>(request.Content);
        byte[]? file = null;
        MediaTypeHeaderValue? fileType = null;
        JsonObject? body = null;
        MediaTypeHeaderValue? bodyType = null;
        foreach (var part in multipart)
        {
            switch (part.Headers.ContentDisposition?.Name?.Trim('"'))
            {
                case "file":
                    file = await part.ReadAsByteArrayAsync(cancellationToken);
                    fileType = part.Headers.ContentType;
                    break;
                case "request":
                    body = JsonNode.Parse(await part.ReadAsStringAsync(cancellationToken))!.AsObject();
                    bodyType = part.Headers.ContentType;
                    break;
            }
        }

        return new FillCall(Assert.IsType<byte[]>(file), fileType, Assert.IsType<JsonObject>(body), bodyType);
    }

    /// <summary>Stavka iz <c>values</c> za zadato polje mapiranja ili <c>null</c> ako ga zahtev ne šalje.</summary>
    public JsonObject? Value(string fieldId) =>
        Request["values"]!.AsArray().OfType<JsonObject>().SingleOrDefault(value => (string?)value["field_id"] == fieldId);
}
