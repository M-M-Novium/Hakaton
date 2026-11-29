using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using TapNi.Api.Tests.Auth;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Zahtevi WebApp-a šalterskog radnika (contracts/staff-api.md).</summary>
public static class Staff
{
    public static async Task<string> LoginAsync(
        HttpClient client, string username = TapNiApiFactory.ClerkUsername, string password = TapNiApiFactory.ClerkPassword)
    {
        using var response = await StaffLoginTests.LoginAsync(client, username, password);
        response.EnsureSuccessStatusCode();
        return (string)(await StaffLoginTests.ReadJsonAsync(response))["access_token"]!;
    }

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Stavke iz <c>GET /api/submissions</c>.</summary>
    public static async Task<JsonArray> ListAsync(HttpClient client, string token)
    {
        using var response = await SendAsync(client, HttpMethod.Get, "/api/submissions", token);
        response.EnsureSuccessStatusCode();
        return (await StaffLoginTests.ReadJsonAsync(response))["submissions"]!.AsArray();
    }
}
