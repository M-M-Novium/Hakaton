using System.Net;
using System.Net.Http.Headers;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Auth;

/// <summary>Task 4.4: identitet terminala preko ključa šaltera (spec staff-auth, contracts/terminal-api.md).</summary>
public sealed class TerminalIdentityTests(PostgresServer server)
{
    private const string DeskKeyHeader = "X-Desk-Key";

    [Fact]
    public async Task Valid_desk_key_identifies_desk_and_institution()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await GetAsync(api.Client, "/api/terminal/me", deskKey: TapNiApiFactory.DeskKey);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await StaffLoginTests.ReadJsonAsync(response);
        Assert.Equal("Šalter 1", (string?)body["desk"]!["name"]);
        Assert.Equal("fpn", (string?)body["institution"]!["slug"]);
        Assert.Equal("Fakultet primenjenih nauka – simulacija", (string?)body["institution"]!["name"]);
    }

    [Fact]
    public async Task Unknown_desk_key_is_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await GetAsync(api.Client, "/api/terminal/me", deskKey: "nepoznat-kljuc-saltera-0123456789abcdef");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_desk_key_is_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await GetAsync(api.Client, "/api/terminal/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Desk_key_is_not_accepted_on_staff_route()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await GetAsync(api.Client, "/api/auth/me", deskKey: TapNiApiFactory.DeskKey);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Staff_token_is_not_accepted_on_terminal_route()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        using var response = await GetAsync(api.Client, "/api/terminal/me", bearerToken: token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? deskKey = null, string? bearerToken = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (deskKey is not null)
        {
            request.Headers.Add(DeskKeyHeader, deskKey);
        }

        if (bearerToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
