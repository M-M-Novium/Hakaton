namespace TapNi.Api.Infrastructure.Pdf;

/// <summary>Veličina nerotirane stranice u PDF tačkama (isti sistem kao <c>placement.rect</c>).</summary>
public sealed record PdfPageSize(float Width, float Height);
