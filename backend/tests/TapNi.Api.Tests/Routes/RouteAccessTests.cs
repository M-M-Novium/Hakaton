using System.Net;
using System.Net.Http.Headers;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Routes;

/// <summary>
/// Pristup rutama iz contracts/staff-api.md, phone-api.md i terminal-api.md: rute radnika traže prijavu, ruta
/// terminala ključ šaltera, a javna polja procesa ne traže ništa. Nijedna ruta više ne odgovara sa 501 (sve
/// mogućnosti iz mvp-flow-a su isporučene).
/// </summary>
public sealed class RouteAccessTests(PostgresServer server)
{
    private const string Id = "0193f2a5-2c10-7b4d-8e53-6f7081920314";
    private const string TemplateId = "0193f2a4-8a00-7c10-9e00-112233445566";

    /// <summary>Rute za radnika iz contracts/staff-api.md (obrasci, procesi, podnesci).</summary>
    public static readonly (string Method, string Path)[] StaffRoutes =
    [
        ("GET", "/api/templates"),
        ("POST", "/api/templates"),
        ("GET", $"/api/templates/{Id}"),
        ("GET", $"/api/templates/{Id}/file"),
        ("PUT", $"/api/templates/{Id}"),
        ("POST", $"/api/templates/{Id}/reanalyze"),
        ("DELETE", $"/api/templates/{Id}"),
        ("GET", "/api/processes"),
        ("POST", "/api/processes"),
        ("GET", $"/api/processes/{Id}"),
        ("PUT", $"/api/processes/{Id}"),
        ("DELETE", $"/api/processes/{Id}"),
        ("GET", $"/api/submissions/{Id}/documents/{TemplateId}"),
        ("POST", $"/api/submissions/{Id}/documents/{TemplateId}/retry"),
        ("GET", "/api/submissions"),
        ("GET", $"/api/submissions/{Id}"),
        ("POST", $"/api/submissions/{Id}/printed"),
        ("DELETE", $"/api/submissions/{Id}"),
    ];

    private const string TerminalSubmissions = "/api/terminal/submissions";
    private const string PublicProcess = $"/api/public/processes/{Id}";

    [Fact]
    public async Task Staff_routes_without_token_are_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var mismatches = new List<string>();
        foreach (var (method, path) in StaffRoutes)
        {
            using var response = await SendAsync(api.Client, method, path);
            if (response.StatusCode != HttpStatusCode.Unauthorized)
            {
                mismatches.Add($"{method} {path}: {(int)response.StatusCode}");
            }
        }

        Assert.Empty(mismatches);
    }

    [Fact]
    public async Task No_staff_route_answers_not_implemented()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        var mismatches = new List<string>();
        foreach (var (method, path) in StaffRoutes)
        {
            using var response = await SendAsync(api.Client, method, path, bearerToken: token);
            if (response.StatusCode is HttpStatusCode.NotImplemented or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                mismatches.Add($"{method} {path}: {(int)response.StatusCode}");
            }
        }

        Assert.Empty(mismatches);
    }

    [Fact]
    public async Task Terminal_route_requires_desk_key()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var withoutKey = await SendAsync(api.Client, "POST", TerminalSubmissions);
        using var withKey = await SendAsync(api.Client, "POST", TerminalSubmissions, deskKey: TapNiApiFactory.DeskKey);

        Assert.Equal(HttpStatusCode.Unauthorized, withoutKey.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withKey.StatusCode);
    }

    [Fact]
    public async Task Public_process_fields_need_no_login()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await SendAsync(api.Client, "GET", PublicProcess);

        // Proces ne postoji, ali odgovor je 404 iz rute, a ne 401.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("process_not_found", (string?)(await StaffLoginTests.ReadJsonAsync(response))["code"]);
    }

    [Fact]
    public async Task Worker_reaches_form_analysis_status()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        using var response = await SendAsync(api.Client, "GET", "/api/form-analysis/status", bearerToken: token);

        // Analizator u testovima nije pokrenut, pa je odgovor 200 sa available: false (ne 403).
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((bool)(await StaffLoginTests.ReadJsonAsync(response))["available"]!);
    }

    [Fact]
    public async Task Removed_packages_routes_do_not_exist()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        using var response = await SendAsync(api.Client, "GET", "/api/packages", bearerToken: token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string method, string path, string? bearerToken = null, string? deskKey = null)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (bearerToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        if (deskKey is not null)
        {
            request.Headers.Add("X-Desk-Key", deskKey);
        }

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
