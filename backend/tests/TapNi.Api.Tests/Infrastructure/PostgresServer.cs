using Npgsql;
using Testcontainers.PostgreSql;
using TapNi.Api.Tests.Infrastructure;

[assembly: AssemblyFixture(typeof(PostgresServer))]

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// Jedan PostgreSQL server za ceo prolaz testova. Svaki test dobija sopstvenu praznu bazu
/// (<see cref="CreateDatabaseAsync"/>) koja se briše posle testa, pa testovi ne dele stanje.
/// </summary>
/// <remarks>
/// Dva režima (bootstrap-architecture, design.md odluka 11):
/// <list type="bullet">
///   <item>lokalno (<c>dotnet test backend</c>): server se podiže preko Testcontainers-a (treba Docker);</item>
///   <item>
///     <c>TAPNI_TEST_POSTGRES</c> postavljen na connection string postojećeg servera (npr. servis <c>db</c> iz
///     Compose-a): koristi se taj server, a testovi prave i brišu samo svoje baze <c>tapni_test_*</c>.
///   </item>
/// </list>
/// </remarks>
public sealed class PostgresServer : IAsyncLifetime
{
    public const string ServerVariable = "TAPNI_TEST_POSTGRES";

    private const string Image = "postgres:17";
    private const string DatabasePrefix = "tapni_test_";

    private PostgreSqlContainer? _container;
    private string _serverConnectionString = string.Empty;

    public async ValueTask InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable(ServerVariable);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            _serverConnectionString = configured;
            return;
        }

        _container = new PostgreSqlBuilder(Image).Build();
        await _container.StartAsync();
        _serverConnectionString = _container.GetConnectionString();
    }

    /// <summary>Pravi novu praznu bazu na serveru; brisanjem vraćenog objekta baza se briše.</summary>
    public async Task<TestDatabase> CreateDatabaseAsync(CancellationToken cancellationToken = default)
    {
        var name = DatabasePrefix + Guid.NewGuid().ToString("N");
        await ExecuteOnServerAsync($"CREATE DATABASE \"{name}\"", cancellationToken);

        var connectionString = new NpgsqlConnectionStringBuilder(_serverConnectionString)
        {
            Database = name,
            // Posle brisanja baze konekcije iz pool-a bi ostale da vise; bez pool-a se zatvaraju odmah.
            Pooling = false,
        }.ConnectionString;

        return new TestDatabase(name, connectionString, this);
    }

    internal Task DropDatabaseAsync(string name) =>
        ExecuteOnServerAsync($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", CancellationToken.None);

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private async Task ExecuteOnServerAsync(string sql, CancellationToken cancellationToken)
    {
        var builder = new NpgsqlConnectionStringBuilder(_serverConnectionString) { Database = "postgres", Pooling = false };
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>Prazna baza jednog testa.</summary>
public sealed class TestDatabase(string name, string connectionString, PostgresServer server) : IAsyncDisposable
{
    public string Name { get; } = name;

    public string ConnectionString { get; } = connectionString;

    public async ValueTask DisposeAsync() => await server.DropDatabaseAsync(Name);
}
