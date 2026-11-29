using System.Text.RegularExpressions;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// Adresa API-ja kakvu vide telefon i terminal (<c>PUBLIC_API_URL</c>, u Compose-u <c>PublicApi__Url</c>) i
/// ograničenje javne rute polja procesa.
/// </summary>
public sealed partial class PublicApiOptions
{
    public const string SectionName = "PublicApi";

    public string Url { get; set; } = "http://localhost:8080";

    /// <summary>Najviše zahteva javnoj ruti polja procesa u minutu, po adresi klijenta.</summary>
    public int ProcessRequestsPerMinute { get; set; } = 60;

    /// <summary>Adresa bez kose crte na kraju, kako je traži contracts/schemas/qr-payload.schema.json.</summary>
    public string BaseUrl => Url.TrimEnd('/');

    public bool IsValid() => BaseUrlRegex().IsMatch(BaseUrl) && ProcessRequestsPerMinute > 0;

    [GeneratedRegex(@"^https?://[^\s/?#]+$", RegexOptions.CultureInvariant)]
    private static partial Regex BaseUrlRegex();
}
