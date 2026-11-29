namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>Popunjen PDF ili kod greške (<c>error_code</c> dokumenta, contracts/staff-api.md).</summary>
public sealed record PdfFillResult(byte[]? File, string? ErrorCode)
{
    public static PdfFillResult Filled(byte[] file) => new(file, null);

    public static PdfFillResult Failed(string errorCode) => new(null, errorCode);
}
