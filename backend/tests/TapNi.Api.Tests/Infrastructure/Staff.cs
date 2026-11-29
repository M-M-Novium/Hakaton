using System.Net.Http.Headers;
using System.Text;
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

    public static Task<HttpResponseMessage> SendJsonAsync(HttpClient client, HttpMethod method, string path, string token, JsonNode body)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary><c>POST /api/templates</c> kao WebApp: <c>multipart/form-data</c> sa delom <c>file</c> i opciono <c>name</c>.</summary>
    public static Task<HttpResponseMessage> UploadTemplateAsync(
        HttpClient client, string token, byte[] file, string fileName = "Prijava za upis.pdf", string? name = null)
    {
        var content = new MultipartFormDataContent();
        var part = new ByteArrayContent(file);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(part, "file", fileName);
        if (name is not null)
        {
            content.Add(new StringContent(name, Encoding.UTF8), "name");
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/templates") { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Telo JSON odgovora; test pada ako status nije očekivan.</summary>
    public static async Task<JsonObject> ReadAsync(HttpResponseMessage response, System.Net.HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == expected, $"Očekivano {(int)expected}, dobijeno {(int)response.StatusCode}: {body}");
        return JsonNode.Parse(body)!.AsObject();
    }

    /// <summary>Stavke iz <c>GET /api/submissions</c>.</summary>
    public static async Task<JsonArray> ListAsync(HttpClient client, string token)
    {
        using var response = await SendAsync(client, HttpMethod.Get, "/api/submissions", token);
        response.EnsureSuccessStatusCode();
        return (await StaffLoginTests.ReadJsonAsync(response))["submissions"]!.AsArray();
    }
}
