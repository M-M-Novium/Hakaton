using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Testcontainers.PostgreSql;

namespace TapNi.Api.Tests;

public sealed class ComposeSmokeTests
{
    private const string ClerkPassword = "test-clerk-password";

    [Fact]
    public async Task ApiStartsOnAnIsolatedDatabaseAndServesCatalogAndLogin()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var sharedServer = Environment.GetEnvironmentVariable("TAPNI_TEST_POSTGRES");
        await using var container = string.IsNullOrWhiteSpace(sharedServer)
            ? new PostgreSqlBuilder("postgres:17").Build()
            : null;

        if (container is not null)
        {
            await container.StartAsync(cancellationToken);
        }

        var server = new NpgsqlConnectionStringBuilder(container?.GetConnectionString() ?? sharedServer!)
        {
            Database = "postgres",
        };
        var database = new NpgsqlConnectionStringBuilder(server.ConnectionString)
        {
            Database = $"tapni_test_{Guid.NewGuid():N}",
        };

        try
        {
            // Startup creates and migrates the unique test database.
            await using var rootFactory = new WebApplicationFactory<Program>();
            await using var factory = rootFactory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Default"] = database.ConnectionString,
                        ["Catalog:Path"] = Environment.GetEnvironmentVariable("TAPNI_TEST_CATALOG")
                            ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../catalog")),
                        ["Jwt:SigningKey"] = "test-only-signing-key-at-least-32-bytes",
                        ["Seed:ClerkPassword"] = ClerkPassword,
                        ["Seed:AdminPassword"] = "test-admin-password",
                        ["Seed:DeskKey"] = "test-only-desk-key-at-least-32-bytes",
                        ["Analyzer:BaseUrl"] = "http://127.0.0.1:1",
                    })));
            using var client = factory.CreateClient();

            using var health = await client.GetFromJsonAsync<JsonDocument>("/health", cancellationToken);
            var report = health!.RootElement;
            Assert.Equal("degraded", report.GetProperty("status").GetString());
            var components = report.GetProperty("components");
            Assert.Equal("up", components.GetProperty("database").GetProperty("status").GetString());
            Assert.Equal("down", components.GetProperty("analyzer").GetProperty("status").GetString());

            using var catalog = await client.GetFromJsonAsync<JsonDocument>("/api/catalog", cancellationToken);
            Assert.NotEmpty(catalog!.RootElement.GetProperty("profile_keys").EnumerateArray());

            using var login = await client.PostAsJsonAsync("/api/auth/login", new
            {
                username = "sluzbenik",
                password = ClerkPassword,
            }, cancellationToken);
            login.EnsureSuccessStatusCode();
            using var response = await login.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken);
            Assert.Equal("Bearer", response!.RootElement.GetProperty("token_type").GetString());
            Assert.False(string.IsNullOrWhiteSpace(response.RootElement.GetProperty("access_token").GetString()));
        }
        finally
        {
            await using var connection = new NpgsqlConnection(server.ConnectionString);
            await connection.OpenAsync(CancellationToken.None);
            await using var drop = connection.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS \"{database.Database}\" WITH (FORCE)";
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }
}
