using System.Net;
using System.Net.Http.Headers;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Realtime;

/// <summary>
/// Task 4.11: terminal se ne povezuje na kanal uživo – nema <c>/hubs/terminal</c>, događaja
/// <c>TerminalStatusChanged</c> ni polja <c>terminal_connected</c>; ključ šaltera važi samo na <c>/api/terminal/*</c>
/// (contracts/realtime-events.md, terminal-api.md).
/// </summary>
public sealed class TerminalHubRemovalTests(PostgresServer server)
{
    [Theory]
    [InlineData("GET", "/hubs/terminal")]
    [InlineData("POST", "/hubs/terminal/negotiate?negotiateVersion=1")]
    public async Task Terminal_hub_no_longer_exists(string method, string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        // Prijavljen radnik vidi da ruta ne postoji (404). Ključ šaltera van /api/terminal/* nikoga ne prijavljuje, a
        // podrazumevana politika važi i za nepostojeće adrese, pa neprijavljen klijent dobija 401 i ne saznaje koje
        // rute postoje.
        using var withDeskKey = new HttpRequestMessage(new HttpMethod(method), path);
        withDeskKey.Headers.Add("X-Desk-Key", TapNiApiFactory.DeskKey);
        using var withToken = new HttpRequestMessage(new HttpMethod(method), path);
        withToken.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var first = await api.Client.SendAsync(withDeskKey, cancellationToken);
        using var second = await api.Client.SendAsync(withToken, cancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
    }

    [Fact]
    public async Task Ping_response_has_exactly_the_contract_shape()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/realtime/ping");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await api.Client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await StaffLoginTests.ReadJsonAsync(response)).AsObject();
        Assert.Equal(["ping_id", "sent_at"], body.Select(property => property.Key).Order(StringComparer.Ordinal));
        Assert.True(Guid.TryParse((string?)body["ping_id"], out _));
        Assert.True(DateTimeOffset.TryParse((string?)body["sent_at"], out _));
    }

    [Fact]
    public async Task Desk_key_still_works_on_terminal_routes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/terminal/me");
        request.Headers.Add("X-Desk-Key", TapNiApiFactory.DeskKey);
        using var response = await api.Client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
