using System.Net.Http.Json;
using System.Text.Json;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests;

/// <summary>Task 6.3: brza provera spoja (zdravlje, katalog, prijava) nad izolovanom bazom.</summary>
public sealed class ComposeSmokeTests(PostgresServer server)
{
    [Fact]
    public async Task ApiStartsOnAnIsolatedDatabaseAndServesCatalogAndLogin()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await server.CreateDatabaseAsync(cancellationToken);
        await using var factory = new TapNiApiFactory(database.ConnectionString);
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
            username = TapNiApiFactory.ClerkUsername,
            password = TapNiApiFactory.ClerkPassword,
        }, cancellationToken);
        login.EnsureSuccessStatusCode();
        using var response = await login.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken);
        Assert.Equal("Bearer", response!.RootElement.GetProperty("token_type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(response.RootElement.GetProperty("access_token").GetString()));
    }
}
