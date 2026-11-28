using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Realtime;

/// <summary>
/// Task 4.7: <c>/hubs/desk</c> sa grupom po šalteru i probni signal <c>POST /api/realtime/ping</c>
/// (spec realtime-channel, contracts/realtime-events.md).
/// </summary>
public sealed class DeskHubTests(PostgresServer server)
{
    private const string HubPath = "/hubs/desk";
    private const string SecondClerk = "sluzbenik2";
    private const string SecondClerkPassword = "Test-Sluzbenik2-2026";

    /// <summary>Koliko test čeka da se uveri da događaj NIJE stigao.</summary>
    private static readonly TimeSpan SilenceWindow = TimeSpan.FromMilliseconds(750);

    [Fact]
    public async Task Ping_reaches_every_connection_of_same_desk_and_no_other_desk()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await AddSecondDeskAsync(api);
        var (deskOneToken, deskOneId) = await LoginAsync(api, TapNiApiFactory.ClerkUsername, TapNiApiFactory.ClerkPassword);
        var (deskTwoToken, deskTwoId) = await LoginAsync(api, SecondClerk, SecondClerkPassword);
        Assert.NotEqual(deskOneId, deskTwoId);

        // Dve kartice istog šaltera i jedna kartica drugog šaltera.
        await using var deskOneTabA = await ConnectAsync(api, deskOneToken, deskOneId);
        await using var deskOneTabB = await ConnectAsync(api, deskOneToken, deskOneId);
        await using var deskTwo = await ConnectAsync(api, deskTwoToken, deskTwoId);

        using var response = await PostPingAsync(api.Client, deskOneToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await StaffLoginTests.ReadJsonAsync(response);
        var pingId = (string?)body["ping_id"];
        Assert.False(string.IsNullOrEmpty(pingId));
        Assert.NotNull(body["sent_at"]);

        var receivedA = await deskOneTabA.NextPingAsync(cancellationToken);
        var receivedB = await deskOneTabB.NextPingAsync(cancellationToken);
        foreach (var ping in new[] { receivedA, receivedB })
        {
            Assert.Equal(pingId, ping.GetProperty("ping_id").GetString());
            Assert.Equal(deskOneId, ping.GetProperty("desk_id").GetString());
            Assert.True(ping.TryGetProperty("sent_at", out _));
            Assert.False(string.IsNullOrEmpty(ping.GetProperty("sender").GetProperty("user_id").GetString()));
            Assert.False(string.IsNullOrEmpty(ping.GetProperty("sender").GetProperty("name").GetString()));
        }

        await Task.Delay(SilenceWindow, cancellationToken);
        Assert.Equal(0, deskTwo.PingCount);
    }

    [Fact]
    public async Task Connection_without_token_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => ConnectAsync(api, accessToken: null));

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }

    [Fact]
    public async Task Connection_with_invalid_token_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => ConnectAsync(api, "nije.pravi.token"));

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }

    [Fact]
    public async Task Token_in_access_token_parameter_is_accepted_for_websocket_handshake()
    {
        // Pregledač pri WebSocket rukovanju ne šalje zaglavlje Authorization, pa token stiže kao parametar.
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var (token, _) = await LoginAsync(api, TapNiApiFactory.ClerkUsername, TapNiApiFactory.ClerkPassword);

        using var withToken = await api.Client.PostAsync(
            $"{HubPath}/negotiate?negotiateVersion=1&access_token={Uri.EscapeDataString(token)}", content: null, cancellationToken);
        using var withoutToken = await api.Client.PostAsync($"{HubPath}/negotiate?negotiateVersion=1", content: null, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, withToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);
    }

    [Fact]
    public async Task Ping_requires_login()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await api.Client.PostAsync("/api/realtime/ping", content: null, cancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>Drugi šalter iste ustanove sa sopstvenim radnikom (seed pravi samo jedan).</summary>
    private static async Task AddSecondDeskAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<StaffUser>>();
        var institution = await db.Institutions.SingleAsync(TestContext.Current.CancellationToken);

        var desk = new Desk
        {
            Institution = institution,
            Name = "Šalter 2",
            DeskKeyHash = DeskKeyHasher.Hash("tapni-test-salter-2-kljuc-nije-tajna-0123456789abcdef"),
        };
        var clerk = new StaffUser
        {
            Institution = institution,
            Desk = desk,
            Username = SecondClerk,
            DisplayName = "Radnik šaltera 2 (simulacija)",
            Role = StaffRole.Clerk,
        };
        clerk.PasswordHash = hasher.HashPassword(clerk, SecondClerkPassword);
        db.AddRange(desk, clerk);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Prijava; vraća token i šalter radnika iz odgovora.</summary>
    private static async Task<(string Token, string DeskId)> LoginAsync(RunningApi api, string username, string password)
    {
        using var response = await StaffLoginTests.LoginAsync(api.Client, username, password);
        response.EnsureSuccessStatusCode();
        var body = await StaffLoginTests.ReadJsonAsync(response);
        return ((string)body["access_token"]!, (string)body["user"]!["desk"]!["id"]!);
    }

    private static Task<HttpResponseMessage> PostPingAsync(HttpClient client, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/realtime/ping");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<DeskConnection> ConnectAsync(RunningApi api, string? accessToken, string? deskId = null)
    {
        var testServer = api.Factory.Server;
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(testServer.BaseAddress, HubPath), options =>
            {
                // TestServer nema pravu mrežu: veza ide kroz njegov handler (long polling).
                options.HttpMessageHandlerFactory = _ => testServer.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                if (accessToken is not null)
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
                }
            })
            .Build();

        var desk = new DeskConnection(connection, deskId);
        try
        {
            await connection.StartAsync(TestContext.Current.CancellationToken);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        return desk;
    }
}
