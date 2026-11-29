using System.Text.Json;
using System.Text.Json.Nodes;

namespace TapNi.Api.Infrastructure.Http;

/// <summary>
/// Čita JSON objekat iz tela zahteva radnika, uz ograničenje veličine. Ne baca izuzetke sa sadržajem tela:
/// prevelik, prazan ili neispravan JSON (i ponovljeno ime svojstva) daje <c>null</c>.
/// </summary>
public static class JsonBody
{
    public static async Task<JsonObject?> ReadObjectAsync(HttpRequest request, int maxBytes, CancellationToken cancellationToken)
    {
        if (request.ContentLength > maxBytes)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        try
        {
            return JsonNode.Parse(
                new ReadOnlySpan<byte>(buffer.GetBuffer(), 0, (int)buffer.Length),
                documentOptions: new JsonDocumentOptions { MaxDepth = 16 }) as JsonObject;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
