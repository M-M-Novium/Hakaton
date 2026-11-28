using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Health;

/// <summary>
/// Task 4.6: <c>GET /health</c> prijavljuje API, bazu i analizator odvojeno (spec dev-environment), a
/// <c>GET /api/form-analysis/status</c> daje radniku stanje analizatora (spec form-analysis).
/// </summary>
public sealed class HealthEndpointTests(PostgresServer server)
{
    [Fact]
    public async Task Everything_up_is_healthy()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Healthy());

        using var response = await api.Client.GetAsync("/health", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await StaffLoginTests.ReadJsonAsync(response);
        Assert.Equal("healthy", (string?)report["status"]);
        Assert.NotNull(report["checked_at"]);

        var components = report["components"]!;
        Assert.Equal("up", (string?)components["api"]!["status"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)components["api"]!["version"]));
        Assert.Equal(RepositoryCatalogKeyCount(), (int?)components["api"]!["catalog_keys"]);
        Assert.Equal("up", (string?)components["database"]!["status"]);
        AssertAnalyzer(components["analyzer"]!, "up", FakeAnalyzerHandler.Version, FakeAnalyzerHandler.CatalogKeys);
    }

    [Theory]
    [InlineData("unreachable")]
    [InlineData("failing")]
    public async Task Analyzer_down_is_degraded_and_rest_is_reported_independently(string mode)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = mode == "failing" ? FakeAnalyzerHandler.Failing() : FakeAnalyzerHandler.Unreachable();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);

        using var response = await api.Client.GetAsync("/health", cancellationToken);

        // Nedostupan analizator ne obara API: odgovor je i dalje 200.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await StaffLoginTests.ReadJsonAsync(response);
        Assert.Equal("degraded", (string?)report["status"]);
        Assert.Equal("up", (string?)report["components"]!["api"]!["status"]);
        Assert.Equal("up", (string?)report["components"]!["database"]!["status"]);
        AssertAnalyzer(report["components"]!["analyzer"]!, "down", version: null, catalogKeys: null);
    }

    [Fact]
    public async Task Database_down_is_unhealthy_with_503()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Healthy());
        _ = api.Factory.Services; // API je pokrenut i migrirao bazu; tek onda baza nestaje.
        await server.DropDatabaseAsync(api.Database.Name);

        using var response = await api.Client.GetAsync("/health", cancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var report = await StaffLoginTests.ReadJsonAsync(response);
        Assert.Equal("unhealthy", (string?)report["status"]);
        Assert.Equal("down", (string?)report["components"]!["database"]!["status"]);
        Assert.Equal("up", (string?)report["components"]!["api"]!["status"]);
        Assert.Equal("up", (string?)report["components"]!["analyzer"]!["status"]);
    }

    [Fact]
    public async Task Worker_sees_available_analyzer_with_version_and_keys()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Healthy());
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/form-analysis/status");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await api.Client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await StaffLoginTests.ReadJsonAsync(response);
        Assert.True((bool)body["available"]!);
        Assert.Equal(FakeAnalyzerHandler.Version, (string?)body["version"]);
        Assert.Equal(FakeAnalyzerHandler.CatalogKeys, (int?)body["catalog_keys"]);
    }

    [Fact]
    public async Task Form_analysis_status_requires_login()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Healthy());

        using var response = await api.Client.GetAsync("/api/form-analysis/status", cancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static void AssertAnalyzer(JsonNode analyzer, string status, string? version, int? catalogKeys)
    {
        Assert.Equal(status, (string?)analyzer["status"]);
        Assert.Equal(version, (string?)analyzer["version"]);
        Assert.Equal(catalogKeys, (int?)analyzer["catalog_keys"]);
    }

    private static int RepositoryCatalogKeyCount() => CatalogLoader.Load(RepositoryPaths.CatalogDirectory).ProfileKeys.Count;
}
