using iText.Kernel.Pdf;

namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>
/// Popunjavanje AcroForm obrazaca (TAPNI_SPEC.md 7.5). Implementacija je zamenljiva; podrazumevana je iText.
/// </summary>
public interface IPdfFormFiller
{
    /// <summary>
    /// Upisuje vrednosti u polja šablona (ključ je naziv PDF polja) i vraća poravnat (flatten) PDF.
    /// </summary>
    Task<byte[]> FillAsync(
        byte[] template,
        IReadOnlyDictionary<string, string> fieldValues,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// iText implementacija. iText je pod AGPL licencom: prihvatljivo za hakaton, za komercijalnu verziju treba
/// kupiti licencu ili zameniti implementaciju. Popunjavanje stiže sa promenom <c>mvp-flow-a</c>.
/// </summary>
public sealed class ITextPdfFormFiller : IPdfFormFiller
{
    /// <summary>Verzija iText biblioteke koja je stvarno učitana (dokaz da je paket povezan).</summary>
    public static string LibraryVersion { get; } =
        typeof(PdfDocument).Assembly.GetName().Version?.ToString() ?? "nepoznata";

    public Task<byte[]> FillAsync(
        byte[] template,
        IReadOnlyDictionary<string, string> fieldValues,
        CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Popunjavanje PDF obrazaca još nije isporučeno; dolazi sa promenom mvp-flow-a.");
}

public static class PdfServiceCollectionExtensions
{
    public static IServiceCollection AddPdf(this IServiceCollection services)
    {
        services.AddSingleton<IPdfFormFiller, ITextPdfFormFiller>();
        return services;
    }
}
