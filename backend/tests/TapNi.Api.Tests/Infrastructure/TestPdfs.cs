using iText.Forms;
using iText.Forms.Fields;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Pravi PDF-ove za testove obrazaca: AcroForm sa zadatim poljima ili običan PDF zadatih stranica.</summary>
public static class TestPdfs
{
    /// <summary>Polja iz contracts/examples/analysis-result.json (<c>placement.pdf_field_name</c>).</summary>
    public static readonly string[] ExampleFieldNames =
        ["ime", "prezime", "jmbg", "datum_rodjenja", "studijski_program", "svrha", "potpis", "datum"];

    /// <summary>Jedna A4 stranica sa tekstualnim AcroForm poljima zadatih naziva.</summary>
    public static byte[] WithFields(params string[] fieldNames)
    {
        using var buffer = new MemoryStream();
        using (var document = new PdfDocument(new PdfWriter(buffer)))
        {
            var page = document.AddNewPage(PageSize.A4);
            var form = PdfAcroForm.GetAcroForm(document, true);
            for (var i = 0; i < fieldNames.Length; i++)
            {
                var field = new TextFormFieldBuilder(document, fieldNames[i])
                    .SetWidgetRectangle(new Rectangle(50, 780 - (i * 30), 300, 20))
                    .SetPage(page)
                    .CreateText();
                form.AddField(field, page);
            }
        }

        return buffer.ToArray();
    }

    /// <summary>Običan PDF (bez AcroForm polja) sa stranicama zadatih veličina.</summary>
    public static byte[] Plain(params (float Width, float Height)[] pages)
    {
        using var buffer = new MemoryStream();
        using (var document = new PdfDocument(new PdfWriter(buffer)))
        {
            foreach (var (width, height) in pages)
            {
                document.AddNewPage(new PageSize(width, height));
            }
        }

        return buffer.ToArray();
    }
}
