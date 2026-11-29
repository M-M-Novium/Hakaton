using System.Net;
using System.Net.Http.Headers;
using TapNi.Api.Tests.Infrastructure;
using TapNi.Api.Tests.Routes;

namespace TapNi.Api.Tests.Auth;

/// <summary>
/// Task 4.10: jedna uloga osoblja – šalterski radnik vezan za šalter (spec staff-auth, TAPNI_SPEC.md 4.4).
/// Da radnik prolazi proveru pristupa na rutama obrazaca, procesa i podnesaka (501, ne 401/403) proverava
/// <see cref="NotImplementedRoutesTests.Worker_gets_501_on_every_staff_route"/>.
/// </summary>
public sealed class SingleStaffRoleTests(PostgresServer server)
{
    /// <summary>Sve službene rute: tok A i C, plus rute koje već rade.</summary>
    private static IEnumerable<(string Method, string Path)> WorkerRoutes() =>
        NotImplementedRoutesTests.StaffRoutes.Concat(NotImplementedRoutesTests.DeliveredStaffRoutes).Concat(
        [
            ("GET", "/api/auth/me"),
            ("POST", "/api/realtime/ping"),
            ("GET", "/api/form-analysis/status"),
            ("POST", "/hubs/desk/negotiate?negotiateVersion=1"),
        ]);

    [Fact]
    public async Task Desk_key_is_not_accepted_on_any_worker_route()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var mismatches = await CollectStatusMismatchesAsync(
            api.Client, request => request.Headers.Add("X-Desk-Key", TapNiApiFactory.DeskKey), HttpStatusCode.Unauthorized);

        Assert.True(mismatches.Count == 0, "Ključ šaltera je prošao na rutama radnika:\n" + string.Join('\n', mismatches));
    }

    [Fact]
    public async Task Token_without_desk_is_forbidden_on_every_worker_route()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await ForgeTokenAsync(api, role: "clerk", includeDesk: false);

        var mismatches = await CollectStatusMismatchesAsync(api.Client, Bearer(token), HttpStatusCode.Forbidden);

        Assert.True(mismatches.Count == 0, "Radnik bez šaltera je prošao:\n" + string.Join('\n', mismatches));
    }

    [Fact]
    public async Task Former_admin_role_is_forbidden_on_every_worker_route()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await ForgeTokenAsync(api, role: "admin", includeDesk: true);

        var mismatches = await CollectStatusMismatchesAsync(api.Client, Bearer(token), HttpStatusCode.Forbidden);

        Assert.True(mismatches.Count == 0, "Uloga admin je prošla:\n" + string.Join('\n', mismatches));
    }

    [Fact]
    public async Task Control_forged_clerk_token_with_desk_is_accepted()
    {
        // Kontrola za dva testa iznad: isto sastavljen token sa ulogom clerk i šalterom prolazi, pa 403 iznad dolazi
        // od uloge ili šaltera, a ne od načina sastavljanja tokena.
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await ForgeTokenAsync(api, role: "clerk", includeDesk: true);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        Bearer(token)(request);
        using var response = await api.Client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_issues_clerk_role_with_desk()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var user = (await StaffLoginTests.LoginAndReadAsync(api.Client))["user"]!;

        Assert.Equal("clerk", (string?)user["role"]);
        Assert.NotNull(user["desk"]);
    }

    private static Action<HttpRequestMessage> Bearer(string token) =>
        request => request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

    /// <summary>Token potpisan pravim test ključem, sa identitetom demo radnika, ali sa zadatom ulogom i šalterom.</summary>
    private static async Task<string> ForgeTokenAsync(RunningApi api, string role, bool includeDesk)
    {
        var user = (await StaffLoginTests.LoginAndReadAsync(api.Client))["user"]!;
        var claims = new Dictionary<string, object>
        {
            ["sub"] = (string)user["id"]!,
            ["name"] = (string)user["display_name"]!,
            ["role"] = role,
            ["institution_id"] = (string)user["institution"]!["id"]!,
        };
        if (includeDesk)
        {
            claims["desk_id"] = (string)user["desk"]!["id"]!;
        }

        var now = DateTime.UtcNow;
        return TestTokens.Create(claims, now.AddMinutes(-5), now.AddMinutes(5));
    }

    private static async Task<List<string>> CollectStatusMismatchesAsync(
        HttpClient client, Action<HttpRequestMessage> authenticate, HttpStatusCode expected)
    {
        var mismatches = new List<string>();
        foreach (var (method, path) in WorkerRoutes())
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            authenticate(request);
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            if (response.StatusCode != expected)
            {
                mismatches.Add($"{method} {path}: {(int)response.StatusCode}");
            }
        }

        return mismatches;
    }
}
