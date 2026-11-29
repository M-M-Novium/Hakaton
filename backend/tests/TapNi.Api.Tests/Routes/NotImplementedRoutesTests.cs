using System.Net;
using System.Net.Http.Headers;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Routes;

/// <summary>
/// Task 4.5: rute koje isporučuje mvp-flow-a postoje i odgovaraju sa 501 <c>not_implemented</c>
/// (spec dev-environment), uz proveru pristupa iz contracts/staff-api.md, phone-api.md i terminal-api.md.
/// </summary>
public sealed class NotImplementedRoutesTests(PostgresServer server)
{
    private const string Id = "0193f2a5-2c10-7b4d-8e53-6f7081920314";
    private const string TemplateId = "0193f2a4-8a00-7c10-9e00-112233445566";

    /// <summary>Rute za radnika iz contracts/staff-api.md koje još nisu isporučene (dokumenti, obrasci, procesi).</summary>
    public static readonly (string Method, string Path)[] StaffRoutes =
    [
        ("GET", $"/api/submissions/{Id}/documents/{TemplateId}"),
        ("POST", $"/api/submissions/{Id}/documents/{TemplateId}/retry"),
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
    ];

    /// <summary>Rute podnesaka isporučene u mvp-flow-a 1.4 i 1.5; i one traže prijavu.</summary>
    public static readonly (string Method, string Path)[] DeliveredStaffRoutes =
    [
        ("GET", "/api/submissions"),
        ("GET", $"/api/submissions/{Id}"),
        ("POST", $"/api/submissions/{Id}/printed"),
        ("DELETE", $"/api/submissions/{Id}"),
    ];

    private const string TerminalSubmissions = "/api/terminal/submissions";
    private const string PublicProcess = $"/api/public/processes/{Id}";

    [Fact]
    public async Task Worker_gets_501_on_every_staff_route()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = (string)(await StaffLoginTests.LoginAndReadAsync(api.Client))["access_token"]!;

        var mismatches = new List<string>();
        foreach (var (method, path) in StaffRoutes)
        {
            using var response = await SendAsync(api.Client, method, path, bearerToken: token);
            await CollectIfNotNotImplementedAsync(response, method, path, mismatches);
        }

        Assert.Empty(mismatches);
    }

    [Fact]
    public async Task Staff_routes_without_token_are_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var mismatches = new List<string>();
        foreach (var (method, path) in StaffRoutes.Concat(DeliveredStaffRoutes))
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
    public async Task Terminal_route_requires_desk_key()
    {
        // Ruta je isporučena (mvp-flow-a 1.2); ovde ostaje samo provera pristupa.
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var withoutKey = await SendAsync(api.Client, "POST", TerminalSubmissions);
        using var withKey = await SendAsync(api.Client, "POST", TerminalSubmissions, deskKey: TapNiApiFactory.DeskKey);

        Assert.Equal(HttpStatusCode.Unauthorized, withoutKey.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withKey.StatusCode);
    }

    [Fact]
    public async Task Public_process_fields_answer_501_without_login()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await SendAsync(api.Client, "GET", PublicProcess);

        var mismatches = new List<string>();
        await CollectIfNotNotImplementedAsync(response, "GET", PublicProcess, mismatches);
        Assert.Empty(mismatches);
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

    private static async Task CollectIfNotNotImplementedAsync(
        HttpResponseMessage response, string method, string path, List<string> mismatches)
    {
        if (response.StatusCode != HttpStatusCode.NotImplemented)
        {
            mismatches.Add($"{method} {path}: očekivano 501, dobijeno {(int)response.StatusCode}");
            return;
        }

        if (response.Content.Headers.ContentType?.MediaType != "application/problem+json")
        {
            mismatches.Add($"{method} {path}: telo nije application/problem+json");
            return;
        }

        var code = (string?)(await StaffLoginTests.ReadJsonAsync(response))["code"];
        if (code != "not_implemented")
        {
            mismatches.Add($"{method} {path}: code je '{code}', očekivano 'not_implemented'");
        }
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
