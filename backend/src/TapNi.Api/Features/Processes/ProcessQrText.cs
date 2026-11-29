namespace TapNi.Api.Features.Processes;

/// <summary>
/// Tekst stalnog QR koda procesa (contracts/phone-api.md, „QR kod procesa“): adresa servera i identifikator procesa,
/// ništa više. Ne zavisi od naziva ni obrazaca, pa odštampan kod važi dok proces postoji.
/// </summary>
public static class ProcessQrText
{
    public static string For(string baseUrl, Guid processId) =>
        $"tapni://process?v=1&u={Uri.EscapeDataString(baseUrl)}&p={processId}";
}
