using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Čita telo zahteva terminala i proverava oblik prema contracts/schemas/submission.schema.json (design.md
/// mvp-flow-a, odluka 4, korak 1). Ne baca izuzetke sa sadržajem tela: sve što ne odgovara šemi daje <c>null</c>.
/// </summary>
public static partial class SubmissionRequestReader
{
    /// <summary>Najveći odgovor koji staje u NFC prenos (contracts/phone-api.md).</summary>
    public const int MaxBytes = 65_536;

    private const int MaxValues = 200;
    private const int MaxTextLength = 4000;
    private const int MaxItems = 100;
    private const int MaxItemLength = 100;

    private static readonly HashSet<string> RootProperties = new(StringComparer.Ordinal) { "v", "submission_id", "process_id", "values" };

    public static async Task<SubmissionRequest?> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > MaxBytes)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return Parse(new ReadOnlySpan<byte>(buffer.GetBuffer(), 0, (int)buffer.Length));
    }

    public static SubmissionRequest? Parse(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            return JsonNode.Parse(utf8Json, documentOptions: new JsonDocumentOptions { MaxDepth = 8 }) is JsonObject root
                ? FromRoot(root)
                : null;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException or FormatException)
        {
            // Neispravan JSON ili ponovljeno ime svojstva; poruka izuzetka se ne prenosi dalje.
            return null;
        }
    }

    private static SubmissionRequest? FromRoot(JsonObject root)
    {
        if (root.Any(property => !RootProperties.Contains(property.Key))
            || !IsVersionOne(root["v"])
            || !TryReadUuid(root["submission_id"], out var submissionId)
            || !TryReadUuid(root["process_id"], out var processId)
            || root["values"] is not JsonObject values
            || values.Count is < 1 or > MaxValues)
        {
            return null;
        }

        foreach (var (key, value) in values)
        {
            if (!KeyRegex().IsMatch(key) || !IsAllowedValue(value))
            {
                return null;
            }
        }

        return new SubmissionRequest(submissionId, processId, values);
    }

    private static bool IsVersionOne(JsonNode? node) =>
        node?.GetValueKind() == JsonValueKind.Number
        && decimal.TryParse(node.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var version)
        && version == 1;

    private static bool TryReadUuid(JsonNode? node, out Guid id)
    {
        id = Guid.Empty;
        return node is JsonValue value
            && value.GetValueKind() == JsonValueKind.String
            && Guid.TryParseExact(value.GetValue<string>(), "D", out id);
    }

    private static bool IsAllowedValue(JsonNode? value)
    {
        switch (value?.GetValueKind())
        {
            case JsonValueKind.String:
                return value.GetValue<string>().Length is >= 1 and <= MaxTextLength;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                return true;
            case JsonValueKind.Array:
                var items = value.AsArray();
                if (items.Count > MaxItems)
                {
                    return false;
                }

                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in items)
                {
                    if (item?.GetValueKind() != JsonValueKind.String
                        || item.GetValue<string>() is not { Length: >= 1 and <= MaxItemLength } text
                        || !seen.Add(text))
                    {
                        return false;
                    }
                }

                return true;
            default:
                return false;
        }
    }

    [GeneratedRegex(@"^(custom\.[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*|[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyRegex();
}
