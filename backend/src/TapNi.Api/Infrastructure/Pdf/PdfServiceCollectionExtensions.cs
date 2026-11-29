namespace TapNi.Api.Infrastructure.Pdf;

public static class PdfServiceCollectionExtensions
{
    public static IServiceCollection AddPdf(this IServiceCollection services)
    {
        // Klijent analizatora je tipizovan HttpClient (kratkog veka), pa ni filler nije singleton.
        services.AddTransient<IPdfFormFiller, AnalyzerPdfFormFiller>();
        return services;
    }
}
