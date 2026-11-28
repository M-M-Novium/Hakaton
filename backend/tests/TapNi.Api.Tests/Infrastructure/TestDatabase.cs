namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Prazna baza jednog testa.</summary>
public sealed class TestDatabase(string name, string connectionString, PostgresServer server) : IAsyncDisposable
{
    public string Name { get; } = name;

    public string ConnectionString { get; } = connectionString;

    public async ValueTask DisposeAsync() => await server.DropDatabaseAsync(Name);
}
