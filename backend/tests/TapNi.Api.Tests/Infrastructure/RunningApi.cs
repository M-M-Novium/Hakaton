using Microsoft.Extensions.DependencyInjection;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// API pokrenut nad sopstvenom praznom bazom, sa HTTP klijentom. Brisanjem se gasi API i briše baza.
/// </summary>
public sealed class RunningApi : IAsyncDisposable
{
    private RunningApi(TestDatabase database, TapNiApiFactory factory)
    {
        Database = database;
        Factory = factory;
        Client = factory.CreateClient();
    }

    public TestDatabase Database { get; }

    public TapNiApiFactory Factory { get; }

    public HttpClient Client { get; }

    public static async Task<RunningApi> StartAsync(
        PostgresServer server,
        CancellationToken cancellationToken,
        FakeAnalyzerHandler? analyzer = null,
        Action<IServiceCollection>? configureServices = null,
        IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var database = await server.CreateDatabaseAsync(cancellationToken);
        return new RunningApi(
            database,
            new TapNiApiFactory(database.ConnectionString, overrides, analyzer, configureServices));
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }
}
