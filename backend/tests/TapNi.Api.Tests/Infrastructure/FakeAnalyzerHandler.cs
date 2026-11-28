using System.Net;
using System.Text;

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

    public List<HttpRequestMessage> Requests { get; } = [];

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

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Respond(cancellationToken);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
