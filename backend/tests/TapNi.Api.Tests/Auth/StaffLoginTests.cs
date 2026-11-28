using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.IdentityModel.JsonWebTokens;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Auth;

/// <summary>Task 4.4: prijava radnika i zaštićene rute (spec staff-auth, contracts/staff-api.md).</summary>
public sealed class StaffLoginTests(PostgresServer server)
{
    [Fact]
    public async Task Valid_credentials_return_token_and_account()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await LoginAsync(api.Client, TapNiApiFactory.ClerkUsername, TapNiApiFactory.ClerkPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Bearer", (string?)body["token_type"]);
        Assert.True(DateTimeOffset.Parse((string)body["expires_at"]!) > DateTimeOffset.UtcNow);

        var user = body["user"]!;
        Assert.Equal(TapNiApiFactory.ClerkUsername, (string?)user["username"]);
        Assert.Equal("clerk", (string?)user["role"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)user["display_name"]));
        Assert.Equal("fpn", (string?)user["institution"]!["slug"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)user["desk"]!["name"]));

        // Token nosi identitet, ustanovu i šalter (design.md, odluka 4).
        var token = new JsonWebToken((string)body["access_token"]!);
        Assert.Equal((string?)user["id"], token.Subject);
        Assert.Equal("clerk", token.GetClaim("role").Value);
        Assert.Equal((string?)user["institution"]!["id"], token.GetClaim("institution_id").Value);
        Assert.Equal((string?)user["desk"]!["id"], token.GetClaim("desk_id").Value);
    }

    [Fact]
    public async Task Username_is_case_insensitive()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await LoginAsync(api.Client, "  SLUZBENIK ", TapNiApiFactory.ClerkPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_gets_same_answer_as_unknown_account()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var wrongPassword = await LoginAsync(api.Client, TapNiApiFactory.ClerkUsername, "pogresna-lozinka");
        using var unknownAccount = await LoginAsync(api.Client, "nepostojeci", "pogresna-lozinka");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownAccount.StatusCode);
        var first = await ReadJsonAsync(wrongPassword);
        var second = await ReadJsonAsync(unknownAccount);
        Assert.Equal("invalid_credentials", (string?)first["code"]);
        foreach (var field in new[] { "status", "title", "detail", "code" })
        {
            Assert.True(JsonNode.DeepEquals(first[field], second[field]), $"polje '{field}' otkriva da li nalog postoji");
        }
    }

    [Theory]
    [InlineData(null, "lozinka")]
    [InlineData("sluzbenik", null)]
    [InlineData("  ", "")]
    public async Task Incomplete_login_is_rejected_as_validation_problem(string? username, string? password)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await LoginAsync(api.Client, username, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull((await ReadJsonAsync(response))["errors"]);
    }

    [Fact]
    public async Task Me_returns_account_of_token_owner()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var login = await LoginAndReadAsync(api.Client);

        using var response = await GetMeAsync(api.Client, (string)login["access_token"]!);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(JsonNode.DeepEquals(login["user"], await ReadJsonAsync(response)));
    }

    [Fact]
    public async Task Protected_route_without_token_is_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await api.Client.GetAsync("/api/auth/me", cancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_is_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var user = (await LoginAndReadAsync(api.Client))["user"]!;
        var now = DateTime.UtcNow;

        // Isti potpis i tvrdnje kao pravi token; razlikuje se samo rok važenja.
        using var valid = await GetMeAsync(api.Client, CreateToken(user, issuedAt: now.AddMinutes(-5), expires: now.AddMinutes(5)));
        using var expired = await GetMeAsync(api.Client, CreateToken(user, issuedAt: now.AddHours(-2), expires: now.AddHours(-1)));

        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
    }

    [Fact]
    public async Task Token_signed_with_other_key_is_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var user = (await LoginAndReadAsync(api.Client))["user"]!;
        var now = DateTime.UtcNow;

        using var response = await GetMeAsync(
            api.Client,
            CreateToken(user, now.AddMinutes(-5), now.AddMinutes(5), signingKey: "neki-drugi-kljuc-koji-api-ne-poznaje-0123456789"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Public_routes_work_without_token()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var catalog = await api.Client.GetAsync("/api/catalog", cancellationToken);
        using var health = await api.Client.GetAsync("/health", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    internal static Task<HttpResponseMessage> LoginAsync(HttpClient client, string? username, string? password) =>
        client.PostAsJsonAsync("/api/auth/login", new { username, password }, TestContext.Current.CancellationToken);

    internal static async Task<JsonNode> LoginAndReadAsync(HttpClient client)
    {
        using var response = await LoginAsync(client, TapNiApiFactory.ClerkUsername, TapNiApiFactory.ClerkPassword);
        response.EnsureSuccessStatusCode();
        return await ReadJsonAsync(response);
    }

    internal static async Task<JsonNode> ReadJsonAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

    private static Task<HttpResponseMessage> GetMeAsync(HttpClient client, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static string CreateToken(
        JsonNode user, DateTime issuedAt, DateTime expires, string signingKey = TapNiApiFactory.JwtSigningKey) =>
        TestTokens.Create(
            new Dictionary<string, object>
            {
                ["sub"] = (string)user["id"]!,
                ["name"] = (string)user["display_name"]!,
                ["role"] = (string)user["role"]!,
                ["institution_id"] = (string)user["institution"]!["id"]!,
                ["desk_id"] = (string)user["desk"]!["id"]!,
            },
            issuedAt,
            expires,
            signingKey);
}
