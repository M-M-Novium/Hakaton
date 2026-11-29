using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TapNi.Api.Features.FormAnalysis;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Analyzer;

public sealed class SemanticFieldMatcherTests(PostgresServer server)
{
    [Fact]
    public async Task Analysis_endpoint_returns_semantically_enriched_result()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);
        using var embeddings = new Embeddings(catalog.ProfileKeys.Keys.ToArray());
        using var analyzer = FakeAnalyzerHandler.Analyzing("""
            {"document_type":"zahtev","document_name":"Zahtev","analyzer_version":"rules-4","fields":[
              {"id":"f1","label":"Elektronsko sanduče","type":"text","source":"manual","required":null,
               "profile_key":null,"field_slug":"sanduce","placement":{"page":0,"rect":[0,0,10,10]}}
            ]}
            """, "f1");
        await using var api = await RunningApi.StartAsync(server, cancellation, analyzer, services =>
        {
            services.Configure<SemanticMatchingOptions>(settings =>
            {
                settings.Url = "http://embeddings.test/v1/embeddings";
                settings.Model = "test";
            });
            services.AddHttpClient(nameof(SemanticFieldMatcher)).ConfigurePrimaryHttpMessageHandler(() => embeddings);
        });
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/form-analysis/analyze");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent("%PDF-1.7"u8.ToArray()), "file", "zahtev.pdf");
        request.Content = form;

        using var response = await api.Client.SendAsync(request, cancellation);

        response.EnsureSuccessStatusCode();
        var body = await StaffLoginTests.ReadJsonAsync(response);
        var field = Assert.Single(body["fields"]!.AsArray())!;
        Assert.Equal("contact.email", (string?)field["profile_key"]);
        Assert.Equal("profile", (string?)field["source"]);
        Assert.Equal("/analyze", Assert.Single(analyzer.Requests).RequestUri?.AbsolutePath);
        Assert.Equal(new[] { "Elektronsko sanduče" }, embeddings.Batches[1]);
    }

    [Fact]
    public async Task Uses_cached_catalog_and_preserves_unknown_and_duplicate_fields()
    {
        var catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);
        var handler = new Embeddings(catalog.ProfileKeys.Keys.ToArray());
        var service = new SemanticFieldMatcher(catalog, handler,
            Options.Create(new SemanticMatchingOptions { Url = "http://embeddings.test/v1/embeddings", Model = "test" }),
            NullLogger<SemanticFieldMatcher>.Instance);
        var candidateIds = new HashSet<string> { "f2", "f3", "f4" };
        var cancellation = TestContext.Current.CancellationToken;

        for (var run = 0; run < 2; run++)
        {
            var result = JsonNode.Parse("""
                {"fields":[
                  {"id":"f1","source":"profile","label":"Ime","profile_key":"personal.first_name","type":"text"},
                  {"id":"f2","source":"manual","label":"Elektronsko sanduče","type":"text","field_slug":"sanduce"},
                  {"id":"f3","source":"manual","label":"Dodatna napomena","type":"text","field_slug":"napomena"},
                  {"id":"f4","source":"manual","label":"Lično zvanje","type":"text","field_slug":"zvanje"},
                  {"id":"f5","source":"manual","label":"Polje van liste","type":"text","field_slug":"van_liste"}
                ]}
                """)!.AsObject();

            await service.ApplyAsync(result, candidateIds, cancellation);

            var fields = result["fields"]!.AsArray();
            Assert.Equal("personal.first_name", (string?)fields[0]!["profile_key"]);
            Assert.Equal("contact.email", (string?)fields[1]!["profile_key"]);
            Assert.Equal("profile", (string?)fields[1]!["source"]);
            Assert.False(fields[1]!.AsObject().ContainsKey("field_slug"));
            Assert.Equal("manual", (string?)fields[2]!["source"]);
            Assert.Equal("napomena", (string?)fields[2]!["field_slug"]);
            Assert.Equal("manual", (string?)fields[3]!["source"]);
            Assert.Equal("manual", (string?)fields[4]!["source"]);
        }

        Assert.Equal(3, handler.Batches.Count);
        Assert.Equal(catalog.ProfileKeys.Count, handler.Batches[0].Length);
        Assert.Equal(new[] { "Elektronsko sanduče", "Dodatna napomena", "Lično zvanje" }, handler.Batches[1]);
        Assert.Equal(handler.Batches[1], handler.Batches[2]);
    }

    private sealed class Embeddings(string[] keys) : HttpMessageHandler, IHttpClientFactory
    {
        public List<string[]> Batches { get; } = [];

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var payload = await request.Content!.ReadFromJsonAsync<JsonObject>(cancellationToken);
            var inputs = payload!["input"]!.AsArray().Select(item => (string)item!).ToArray();
            Batches.Add(inputs);
            var data = inputs.Select((input, index) =>
            {
                var vector = new double[keys.Length];
                if (Batches.Count == 1)
                {
                    vector[index] = 1;
                }
                else if (input == "Dodatna napomena")
                {
                    vector[Array.IndexOf(keys, "contact.email")] = 0.6;
                    vector[Array.IndexOf(keys, "contact.phone")] = 0.8;
                }
                else
                {
                    var key = input == "Lično zvanje" ? "personal.first_name" : "contact.email";
                    vector[Array.IndexOf(keys, key)] = 1;
                }
                return new { index, embedding = vector };
            }).ToArray();
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = JsonContent.Create(new { data }) };
        }
    }
}
