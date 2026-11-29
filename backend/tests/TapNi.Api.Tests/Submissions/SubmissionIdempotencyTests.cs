using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 1.3: isti <c>submission_id</c> daje najviše jedan podnesak (contracts/terminal-api.md, „Pravila“;
/// spec submissions, „Idempotentan prijem“).
/// </summary>
public sealed class SubmissionIdempotencyTests(PostgresServer server)
{
    [Fact]
    public async Task Repeated_answer_gets_same_receipt_marked_duplicate_and_stays_one_submission()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var submission = Terminal.ExampleWith();

        using var first = await Terminal.SubmitAsync(api.Client, submission);
        using var second = await Terminal.SubmitAsync(api.Client, submission);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var firstReceipt = await StaffLoginTests.ReadJsonAsync(first);
        var secondReceipt = await StaffLoginTests.ReadJsonAsync(second);
        Assert.False((bool)firstReceipt["duplicate"]!);
        Assert.True((bool)secondReceipt["duplicate"]!);
        Assert.Equal((string?)firstReceipt["submission_id"], (string?)secondReceipt["submission_id"]);
        Assert.Equal(
            DateTimeOffset.Parse((string)firstReceipt["received_at"]!),
            DateTimeOffset.Parse((string)secondReceipt["received_at"]!));
        Assert.Single(await TestData.SubmissionsAsync(api));
    }

    [Fact]
    public async Task Repeated_rejected_answer_gets_same_rejection()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var submission = Terminal.ExampleWith(values => values.Remove("contact.email"));

        using var first = await Terminal.SubmitAsync(api.Client, submission);
        using var second = await Terminal.SubmitAsync(api.Client, submission);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, first.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        var firstProblem = await StaffLoginTests.ReadJsonAsync(first);
        var secondProblem = await StaffLoginTests.ReadJsonAsync(second);
        Assert.Equal(firstProblem["fields"]!.ToJsonString(), secondProblem["fields"]!.ToJsonString());
        Assert.Equal((string?)firstProblem["submission_id"], (string?)secondProblem["submission_id"]);
        Assert.Single(await TestData.SubmissionsAsync(api));
    }

    [Fact]
    public async Task Same_answer_arriving_at_the_same_time_creates_exactly_one_submission()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var body = Terminal.ExampleWith().ToJsonString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Terminal.SubmitRawAsync(api.Client, body)));

        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            var duplicates = new List<bool>();
            foreach (var response in responses)
            {
                duplicates.Add((bool)(await StaffLoginTests.ReadJsonAsync(response))["duplicate"]!);
            }

            Assert.Equal(1, duplicates.Count(duplicate => !duplicate));
            Assert.Single(await TestData.SubmissionsAsync(api));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Answer_for_closed_submission_is_rejected_as_already_processed_and_data_does_not_come_back()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var submission = Terminal.ExampleWith();
        using (var first = await Terminal.SubmitAsync(api.Client, submission))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        await CloseAllAsync(api);

        using var again = await Terminal.SubmitAsync(api.Client, submission);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("submission_closed", (string?)(await StaffLoginTests.ReadJsonAsync(again))["code"]);
        var row = Assert.Single(await TestData.SubmissionsAsync(api));
        Assert.Equal(SubmissionStatus.Closed, row.Status);
        Assert.Null(row.Data);
    }

    [Fact]
    public async Task Corrected_answer_with_new_identifier_is_a_new_submission()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);

        using var rejected = await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(values => values.Remove("contact.email")));
        using var corrected = await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        Assert.False((bool)(await StaffLoginTests.ReadJsonAsync(corrected))["duplicate"]!);
        var rows = await TestData.SubmissionsAsync(api);
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, row => row.Status == SubmissionStatus.Rejected);
        Assert.Contains(rows, row => row.Status == SubmissionStatus.Received);
    }

    /// <summary>Stanje posle štampe ili odbacivanja: prazan zapis <c>closed</c> (design.md mvp-flow-a, odluka 4).</summary>
    private static async Task CloseAllAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Submissions.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(x => x.Status, SubmissionStatus.Closed)
                .SetProperty(x => x.Data, (string?)null)
                .SetProperty(x => x.Problems, (string?)null),
            TestContext.Current.CancellationToken);
    }
}
