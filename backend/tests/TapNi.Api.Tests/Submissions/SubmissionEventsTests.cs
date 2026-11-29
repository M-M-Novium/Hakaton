using System.Text.Json;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 1.6: <c>SubmissionReceived</c> i <c>SubmissionRemoved</c> idu samo u grupu šaltera i ne nose vrednosti
/// polja (contracts/realtime-events.md; spec submissions, „Obaveštenje radnika“).
/// </summary>
public sealed class SubmissionEventsTests(PostgresServer server)
{
    /// <summary>Koliko test čeka da se uveri da događaj NIJE stigao.</summary>
    private static readonly TimeSpan SilenceWindow = TimeSpan.FromMilliseconds(750);

    private static readonly string[] ExampleValues =
        ["Đorđe", "Šćepanović", "9999999999999", "2002-05-15", "djordje.simulacija", "8.75", "softversko_inzenjerstvo", "\"sms\""];

    [Fact]
    public async Task Received_event_reaches_only_own_desk_in_list_item_shape_without_values()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var secondDesk = await TestData.AddSecondDeskAsync(api);
        var deskOneToken = await Staff.LoginAsync(api.Client);
        var deskTwoToken = await Staff.LoginAsync(api.Client, SecondDesk.Username, SecondDesk.Password);
        await using var deskOne = await DeskConnection.ConnectAsync(api, deskOneToken);
        await using var deskTwo = await DeskConnection.ConnectAsync(api, deskTwoToken);

        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        var received = await deskOne.NextAsync("SubmissionReceived", cancellationToken);
        var listItem = Assert.Single(await Staff.ListAsync(api.Client, deskOneToken))!;

        // Isti oblik kao stavka liste (realtime-events.md).
        Assert.Equal(
            JsonSerializer.Serialize(JsonDocument.Parse(listItem.ToJsonString()).RootElement),
            JsonSerializer.Serialize(received));
        Assert.Equal("received", received.GetProperty("status").GetString());
        AssertCarriesNoValues(received);

        await Task.Delay(SilenceWindow, cancellationToken);
        Assert.Equal(0, deskTwo.Count("SubmissionReceived"));

        // Terminal drugog šaltera javlja samo drugom šalteru.
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(), SecondDesk.Key))
        {
        }

        var forDeskTwo = await deskTwo.NextAsync("SubmissionReceived", cancellationToken);
        Assert.Equal(secondDesk.DeskId.ToString(), forDeskTwo.GetProperty("desk_id").GetString());
        await Task.Delay(SilenceWindow, cancellationToken);
        Assert.Equal(1, deskOne.Count("SubmissionReceived"));
    }

    [Fact]
    public async Task Rejected_answer_is_announced_as_rejected_without_values()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        await using var desk = await DeskConnection.ConnectAsync(api, await Staff.LoginAsync(api.Client));
        var submission = Terminal.ExampleWith(values => values["personal.jmbg"] = "123456789012");

        using (await Terminal.SubmitAsync(api.Client, submission))
        {
        }

        var received = await desk.NextAsync("SubmissionReceived", cancellationToken);
        Assert.Equal("rejected", received.GetProperty("status").GetString());
        Assert.Equal((string?)submission["submission_id"], received.GetProperty("submission_id").GetString());
        Assert.DoesNotContain("123456789012", received.GetRawText(), StringComparison.Ordinal);
        AssertCarriesNoValues(received);
    }

    [Theory]
    [InlineData("printed")]
    [InlineData("dismissed")]
    public async Task Closing_announces_removal_with_reason(string reason)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var deskId = await TestData.SeedDeskIdAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        await using var desk = await DeskConnection.ConnectAsync(api, token);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        var path = $"/api/submissions/{ContractExamples.SubmissionId}";
        using (reason == "printed"
            ? await Staff.SendAsync(api.Client, HttpMethod.Post, path + "/printed", token)
            : await Staff.SendAsync(api.Client, HttpMethod.Delete, path, token))
        {
        }

        var removed = await desk.NextAsync("SubmissionRemoved", cancellationToken);
        Assert.Equal(
            $$"""{"submission_id":"{{ContractExamples.SubmissionId}}","desk_id":"{{deskId}}","reason":"{{reason}}"}""",
            JsonSerializer.Serialize(removed));
    }

    private static void AssertCarriesNoValues(JsonElement body)
    {
        var text = body.GetRawText();
        foreach (var value in ExampleValues)
        {
            Assert.DoesNotContain(value, text, StringComparison.Ordinal);
        }
    }
}
