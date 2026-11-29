namespace TapNi.Api.Features.Templates;

/// <summary>Ograničenja otpremanja obrasca (contracts/staff-api.md, „POST /api/templates“).</summary>
public static class TemplateLimits
{
    public const long MaxFileBytes = 10 * 1024 * 1024;

    public const int MaxNameLength = 200;

    /// <summary>Telo zahteva sme biti nešto veće od fajla (granice delova i polje <c>name</c>).</summary>
    public const long MaxRequestBytes = MaxFileBytes + (256 * 1024);
}
