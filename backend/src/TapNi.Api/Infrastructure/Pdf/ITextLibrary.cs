using iText.Kernel.Pdf;

namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>
/// iText ostaje u API-ju za čitanje PDF-a (npr. provera da <c>pdf_field_name</c> postoji, <c>mvp-flow-a</c> 3.3);
/// popunjavanje radi analizator. iText je pod AGPL licencom (TAPNI_SPEC.md 7.5).
/// </summary>
public static class ITextLibrary
{
    /// <summary>Verzija iText biblioteke koja je stvarno učitana (dokaz da je paket povezan).</summary>
    public static string Version { get; } = typeof(PdfDocument).Assembly.GetName().Version?.ToString() ?? "nepoznata";
}
