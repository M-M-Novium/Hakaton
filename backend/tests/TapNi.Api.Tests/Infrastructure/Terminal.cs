using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Zahtevi kakve šalje terminal šaltera (contracts/terminal-api.md).</summary>
public static class Terminal
{
    public const string SubmissionsPath = "/api/terminal/submissions";

    public static Task<HttpResponseMessage> SubmitAsync(HttpClient client, JsonObject submission, string? deskKey = TapNiApiFactory.DeskKey) =>
        SubmitRawAsync(client, submission.ToJsonString(), deskKey);

    public static Task<HttpResponseMessage> SubmitRawAsync(HttpClient client, string body, string? deskKey = TapNiApiFactory.DeskKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, SubmissionsPath)
        {
            Content = new StringContent(body, Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
        };
        if (deskKey is not null)
        {
            request.Headers.Add("X-Desk-Key", deskKey);
        }

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Primer <c>submission.json</c> sa novim identifikatorom i izmenama vrednosti.</summary>
    public static JsonObject ExampleWith(Action<JsonObject>? editValues = null, Guid? submissionId = null)
    {
        var submission = ContractExamples.Submission();
        submission["submission_id"] = (submissionId ?? Guid.CreateVersion7()).ToString();
        editValues?.Invoke(submission["values"]!.AsObject());
        return submission;
    }
}
