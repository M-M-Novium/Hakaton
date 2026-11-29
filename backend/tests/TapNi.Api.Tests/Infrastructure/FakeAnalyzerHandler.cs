using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// Lažni analizator obrazaca: zamenjuje HTTP vezu tipizovanog klijenta, pa testovi ne zavise od pokrenutog
/// Python servisa ni od slobodnog porta. Pamti zahteve koje je primio.
/// </summary>
public sealed class FakeAnalyzerHandler : HttpMessageHandler
{
    public const string Version = "rules-1-test";
    public const int CatalogKeys = 25;

    private FakeAnalyzerHandler(Func<CancellationToken, Task<HttpResponseMessage>> respond) => Respond = respond;

    private Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; }

    private Func<FillCall, HttpResponseMessage>? Fill { get; init; }

    private Func<byte[], HttpResponseMessage>? Analyze { get; init; }

    /// <summary>Fajlovi koje je primio na <c>POST /analyze</c>.</summary>
    public List<byte[]> AnalyzeCalls { get; } = [];

    /// <summary>Menja odgovor na <c>/analyze</c> usred testa (npr. druga analiza daje drugi predlog).</summary>
    public Func<byte[], HttpResponseMessage>? AnalyzeOverride { get; set; }

    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Pozivi <c>POST /fill</c> koje je primio, sa delovima <c>file</c> i <c>request</c>.</summary>
    public List<FillCall> FillCalls { get; } = [];

    /// <summary>Menja odgovor na <c>/fill</c> usred testa (npr. analizator posle greške proradi).</summary>
    public Func<FillCall, HttpResponseMessage>? FillOverride { get; set; }

    /// <summary>
    /// Analizator radi: <c>/health</c> je ispravan, a <c>/fill</c> odgovara zadatom funkcijom
    /// (podrazumevano: PDF koji nosi naziv dokumenta, <see cref="FilledPdf"/>).
    /// </summary>
    public static FakeAnalyzerHandler Filling(Func<FillCall, HttpResponseMessage>? fill = null) =>
        new(_ => Task.FromResult(Json(HttpStatusCode.OK, $$"""{"status":"healthy","version":"{{Version}}","catalog_keys":{{CatalogKeys}}}""")))
        {
            Fill = fill ?? (call => Pdf(FilledPdf(call))),
        };

    /// <summary>
    /// Analizator radi: <c>/health</c> je ispravan, a <c>/analyze</c> odgovara zadatom funkcijom (podrazumevano
    /// rezultatom iz contracts/examples/analysis-result.json).
    /// </summary>
    public static FakeAnalyzerHandler Analyzing(Func<byte[], HttpResponseMessage>? analyze = null) =>
        new(_ => Task.FromResult(HealthyResponse()))
        {
            Analyze = analyze ?? (_ => Analysis(ContractExamples.Read("analysis-result.json"))),
        };

    /// <summary>Odgovor <c>200</c> sa rezultatom analize.</summary>
    public static HttpResponseMessage Analysis(JsonObject result) => Json(HttpStatusCode.OK, result.ToJsonString());

    /// <summary>Sadržaj lažnog popunjenog PDF-a za poziv: počinje sa <c>%PDF-</c> i nosi naziv dokumenta.</summary>
    public static byte[] FilledPdf(FillCall call) => Encoding.UTF8.GetBytes($"%PDF-1.7 popunjen: {(string?)call.Request["document_name"]}");

    public static HttpResponseMessage Pdf(byte[] body) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) { Headers = { ContentType = new("application/pdf") } } };

    /// <summary>Problem analizatora (<c>application/problem+json</c>) sa zadatim kodom.</summary>
    public static HttpResponseMessage Problem(HttpStatusCode status, string code) =>
        new(status)
        {
            Content = new StringContent($$"""{"title":"Greška","status":{{(int)status}},"code":"{{code}}"}""", Encoding.UTF8, "application/problem+json"),
        };

    /// <summary>Analizator radi: <c>GET /health</c> vraća verziju i broj ključeva kataloga.</summary>
    public static FakeAnalyzerHandler Healthy() => new(_ => Task.FromResult(
        Json(HttpStatusCode.OK, $$"""{"status":"ok","version":"{{Version}}","catalog_keys":{{CatalogKeys}}}""")));

    /// <summary>Analizator odgovara, ali greškom.</summary>
    public static FakeAnalyzerHandler Failing(HttpStatusCode status = HttpStatusCode.InternalServerError) =>
        new(_ => Task.FromResult(Json(status, """{"detail":"greska"}""")));

    /// <summary>Analizator je ugašen: veza se odbija.</summary>
    public static FakeAnalyzerHandler Unreachable() =>
        new(_ => throw new HttpRequestException("Connection refused"));

    /// <summary>Analizator odgovara uspehom, ali telo nije JSON.</summary>
    public static FakeAnalyzerHandler Garbled() =>
        new(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>nije analizator</html>", Encoding.UTF8, "application/json"),
        }));

    /// <summary>Analizator ne odgovara dok ga ne prekine rok klijenta.</summary>
    public static FakeAnalyzerHandler Hanging() => new(async cancellationToken =>
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("Nedostižno.");
    });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        var analyze = AnalyzeOverride ?? Analyze;
        if (analyze is not null && request.RequestUri?.AbsolutePath == "/analyze")
        {
            var file = await AnalyzedFileAsync(request, cancellationToken);
            lock (AnalyzeCalls)
            {
                AnalyzeCalls.Add(file);
            }

            return analyze(file);
        }

        var fill = FillOverride ?? Fill;
        if (fill is not null && request.RequestUri?.AbsolutePath == "/fill")
        {
            var call = await FillCall.ReadAsync(request, cancellationToken);
            lock (FillCalls)
            {
                FillCalls.Add(call);
            }

            return fill(call);
        }

        return await Respond(cancellationToken);
    }

    private static HttpResponseMessage HealthyResponse() =>
        Json(HttpStatusCode.OK, $$"""{"status":"healthy","version":"{{Version}}","catalog_keys":{{CatalogKeys}}}""");

    private static async Task<byte[]> AnalyzedFileAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var multipart = (MultipartFormDataContent)request.Content!;
        var file = multipart.Single(part => part.Headers.ContentDisposition?.Name?.Trim('"') == "file");
        return await file.ReadAsByteArrayAsync(cancellationToken);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
