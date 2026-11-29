namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>
/// Pravi popunjen PDF jednog obrasca za jedan podnesak (TAPNI_SPEC.md 7.5). Implementacija je zamenljiva;
/// podrazumevana je <see cref="AnalyzerPdfFormFiller"/> (popunjava analizator, contracts/analyzer-api.md).
/// </summary>
public interface IPdfFormFiller
{
    /// <summary>Ne baca izuzetak zbog neuspelog popunjavanja; neuspeh je <see cref="PdfFillResult.ErrorCode"/>.</summary>
    Task<PdfFillResult> FillAsync(PdfFillRequest request, CancellationToken cancellationToken = default);
}
