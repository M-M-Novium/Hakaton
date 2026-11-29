using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Analyzer;

/// <summary>Task 4.6: tipizovan klijent analizatora sa lažnim analizatorom koji radi i koji ne radi.</summary>
public sealed class AnalyzerClientTests
{
    [Fact]
    public async Task Healthy_analyzer_reports_version_and_catalog_keys()
    {
        var handler = FakeAnalyzerHandler.Healthy();

        var status = await CreateClient(handler).GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new AnalyzerStatus(true, FakeAnalyzerHandler.Version, FakeAnalyzerHandler.CatalogKeys), status);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("http://analyzer.test/health", request.RequestUri?.ToString());
    }

    [Fact]
    public async Task Error_status_means_unavailable()
    {
        var status = await CreateClient(FakeAnalyzerHandler.Failing()).GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AnalyzerStatus.Unavailable, status);
    }

    [Fact]
    public async Task Refused_connection_means_unavailable()
    {
        var status = await CreateClient(FakeAnalyzerHandler.Unreachable()).GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AnalyzerStatus.Unavailable, status);
    }

    [Fact]
    public async Task Response_that_is_not_json_means_unavailable()
    {
        var status = await CreateClient(FakeAnalyzerHandler.Garbled()).GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AnalyzerStatus.Unavailable, status);
    }

    [Fact]
    public async Task Analyzer_that_does_not_answer_is_cut_off_by_health_timeout()
    {
        var stopwatch = Stopwatch.StartNew();

        var status = await CreateClient(FakeAnalyzerHandler.Hanging(), healthTimeoutSeconds: 1)
            .GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AnalyzerStatus.Unavailable, status);
        Assert.InRange(stopwatch.Elapsed, TimeSpan.FromSeconds(0.9), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Cancellation_by_caller_is_not_reported_as_unavailable()
    {
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(FakeAnalyzerHandler.Hanging()).GetStatusAsync(caller.Token));
    }

    private static AnalyzerClient CreateClient(FakeAnalyzerHandler handler, int healthTimeoutSeconds = 3) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("http://analyzer.test/") },
            Options.Create(new AnalyzerOptions { HealthTimeoutSeconds = healthTimeoutSeconds }),
            NullLogger<AnalyzerClient>.Instance);
}
