using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Pdf;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Pdf;

/// <summary>
/// Task 4.8: <see cref="IPdfFormFiller"/> sa registrovanom iText implementacijom koja još ne popunjava
/// (TAPNI_SPEC.md 7.5; popunjavanje stiže sa mvp-flow-a).
/// </summary>
public sealed class PdfFormFillerTests(PostgresServer server)
{
    [Fact]
    public async Task Api_resolves_itext_form_filler_as_single_instance()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var first = api.Factory.Services.GetRequiredService<IPdfFormFiller>();
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var second = scope.ServiceProvider.GetRequiredService<IPdfFormFiller>();

        Assert.IsType<ITextPdfFormFiller>(first);
        Assert.Same(first, second);
    }

    [Fact]
    public void Itext_library_is_loaded()
    {
        // Verzija dolazi iz učitanog iText sklopa; „nepoznata“ bi značilo da paket nije stvarno povezan.
        Assert.StartsWith("9.", ITextPdfFormFiller.LibraryVersion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Filling_is_not_delivered_yet_and_says_so()
    {
        var filler = new ITextPdfFormFiller();

        var exception = await Assert.ThrowsAsync<NotImplementedException>(() => filler.FillAsync(
            template: [],
            fieldValues: new Dictionary<string, string> { ["ime"] = "Marko" },
            TestContext.Current.CancellationToken));

        Assert.Contains("mvp-flow-a", exception.Message, StringComparison.Ordinal);
    }
}
