using iText.Forms;
using iText.Kernel.Pdf;

namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>
/// Čita iz sačuvanog praznog obrasca ono što server proverava pri potvrdi mapiranja (design.md mvp-flow-a, odluka 8):
/// nazive AcroForm polja i veličine stranica. Server ne veruje klijentu, nego samom PDF-u. Fajl je nepouzdan ulaz:
/// samo se čita, a svaka greška znači da PDF nije čitljiv.
/// </summary>
public static class PdfFormInspector
{
    /// <returns><c>null</c> ako PDF ne može da se otvori (oštećen, odsečen, zaštićen lozinkom).</returns>
    public static PdfLayout? Read(byte[] pdf)
    {
        try
        {
            using var document = new PdfDocument(new PdfReader(new MemoryStream(pdf, writable: false)));
            var form = PdfAcroForm.GetAcroForm(document, false);
            var fieldNames = form?.GetAllFormFields().Keys.ToHashSet(StringComparer.Ordinal) ?? [];

            var pages = new List<PdfPageSize>(document.GetNumberOfPages());
            for (var number = 1; number <= document.GetNumberOfPages(); number++)
            {
                var size = document.GetPage(number).GetPageSize();
                pages.Add(new PdfPageSize(size.GetWidth(), size.GetHeight()));
            }

            return new PdfLayout(fieldNames, pages);
        }
        catch (Exception)
        {
            // iText baca različite izuzetke za oštećen fajl; poruka se ne prenosi dalje.
            return null;
        }
    }
}
