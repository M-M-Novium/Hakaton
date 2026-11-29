using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Pdf;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Pdf;

/// <summary>
/// mvp-flow-a 2.2: <see cref="IPdfFormFiller"/> popunjava preko analizatora (<c>POST /fill</c>,
/// contracts/analyzer-api.md; odluka tima 29.11.2026.). iText ostaje u API-ju za čitanje PDF-a.
/// </summary>
public sealed class PdfFormFillerTests(PostgresServer server)
{
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Fact]
    public async Task Api_resolves_analyzer_form_filler()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await using var scope = api.Factory.Services.CreateAsyncScope();

        Assert.IsType<AnalyzerPdfFormFiller>(scope.ServiceProvider.GetRequiredService<IPdfFormFiller>());
    }

    [Fact]
    public void Itext_library_is_still_loaded_for_reading_pdfs()
    {
        Assert.StartsWith("9.", ITextLibrary.Version, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_follows_fill_request_contract_and_pdf_comes_back()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Filling();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var filler = scope.ServiceProvider.GetRequiredService<IPdfFormFiller>();
        var mapping = ContractExamples.Read("analysis-result.json");
        var template = TestData.TemplateFile("Prijava");

        var result = await filler.FillAsync(
            new PdfFillRequest(template, "Prijava", mapping, [new PdfFieldValue("f1", "Ђорђе", "Ђорђе")]),
            cancellationToken);

        Assert.Null(result.ErrorCode);
        var call = Assert.Single(analyzer.FillCalls);
        Assert.Equal(FakeAnalyzerHandler.FilledPdf(call), result.File);
        Assert.Equal(template, call.File);
        Assert.Equal("application/pdf", call.FileContentType?.MediaType);
        Assert.Equal("application/json", call.RequestContentType?.MediaType);
        Assert.Equal(1, (int)call.Request["v"]!);
        Assert.Equal("Prijava", (string?)call.Request["document_name"]);
        Assert.True(JsonNode.DeepEquals(mapping, call.Request["mapping"]));
        Assert.Equal("""[{"field_id":"f1","value":"Ђорђе","text":"Ђорђе"}]""", call.Request["values"]!.ToJsonString(Readable));
    }

    public static TheoryData<string, int, string> AnalyzerProblems() => new()
    {
        { "field_missing_in_template", 422, "field_missing_in_template" },
        { "unreadable_file", 422, "unreadable_file" },
        { "nepoznat_kod", 500, AnalyzerFillResult.FillFailed },
    };

    [Theory]
    [MemberData(nameof(AnalyzerProblems))]
    public async Task Analyzer_problem_code_becomes_document_error_code(string code, int status, string expected)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Filling(_ => FakeAnalyzerHandler.Problem((HttpStatusCode)status, code));

        var result = await FillOnceAsync(analyzer, cancellationToken);

        Assert.Null(result.File);
        Assert.Equal(expected, result.ErrorCode);
    }

    [Fact]
    public async Task Analyzer_without_fill_route_or_down_means_analyzer_unavailable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var withoutRoute = FakeAnalyzerHandler.Filling(_ => FakeAnalyzerHandler.Problem(HttpStatusCode.NotFound, "x"));

        Assert.Equal(AnalyzerFillResult.AnalyzerUnavailable, (await FillOnceAsync(withoutRoute, cancellationToken)).ErrorCode);
        Assert.Equal(AnalyzerFillResult.AnalyzerUnavailable, (await FillOnceAsync(FakeAnalyzerHandler.Unreachable(), cancellationToken)).ErrorCode);
    }

    private async Task<PdfFillResult> FillOnceAsync(FakeAnalyzerHandler analyzer, CancellationToken cancellationToken)
    {
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var filler = scope.ServiceProvider.GetRequiredService<IPdfFormFiller>();
        return await filler.FillAsync(
            new PdfFillRequest(TestData.TemplateFile("Prijava"), "Prijava", ContractExamples.Read("analysis-result.json"), []),
            cancellationToken);
    }
}
