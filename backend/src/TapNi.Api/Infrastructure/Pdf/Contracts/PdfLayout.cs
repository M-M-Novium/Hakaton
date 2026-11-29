namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>Nazivi AcroForm polja (pun naziv, kao <c>placement.pdf_field_name</c>) i stranice PDF-a, od prve.</summary>
public sealed record PdfLayout(IReadOnlySet<string> FieldNames, IReadOnlyList<PdfPageSize> Pages);
