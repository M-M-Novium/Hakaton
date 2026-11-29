using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using TapNi.Api.Features.Submissions;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 1.7: pozadinsko čišćenje briše podneske kojima je prošao rok (prijem + 24h) i javlja
/// <c>SubmissionRemoved</c> sa razlogom <c>expired</c> (spec submissions, „Brisanje najkasnije posle 24 sata“).
/// </summary>
public sealed class SubmissionCleanupTests(PostgresServer server)
{
    private static readonly TimeSpan SilenceWindow = TimeSpan.FromMilliseconds(750);

    [Fact]
    public async Task Cleaning_after_24_hours_erases_forgotten_submissions_and_tells_the_desk()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        await using var desk = await DeskConnection.ConnectAsync(api, token);

        var received = Guid.CreateVersion7();
        var rejected = Guid.CreateVersion7();
        var printed = Guid.CreateVersion7();
        var fresh = Guid.CreateVersion7();
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(submissionId: received)))
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(values => values.Remove("contact.email"), rejected)))
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(submissionId: printed)))
        using (await Staff.SendAsync(api.Client, HttpMethod.Post, $"/api/submissions/{printed}/printed", token))
        {
        }

        // Rok „svežeg“ podneska je dan kasnije od ostalih, kao da je primljen sutradan.
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(submissionId: fresh)))
        {
        }

        await ShiftDeadlineAsync(api, fresh, TimeSpan.FromDays(1));
        await DrainAsync(desk, "SubmissionReceived", 4);
        await DrainAsync(desk, "SubmissionRemoved", 1);

        // Lažni sat čistača: 24 sata i minut posle prijema.
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow + TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1));
        var cleaner = ActivatorUtilities.CreateInstance<SubmissionCleaner>(api.Factory.Services, (TimeProvider)clock);

        var removed = await cleaner.DeleteExpiredAsync(cancellationToken);

        Assert.Equal(3, removed);
        var rows = await TestData.SubmissionsAsync(api);
        var kept = Assert.Single(rows);
        Assert.Equal(fresh, kept.Id);

        // Ostali su samo dokumenti svežeg podneska (u testu neuspeli, jer analizator ne radi).
        Assert.Equal(kept.Documents.Count, await CountDocumentsAsync(api));

        var events = new[]
        {
            await desk.NextAsync("SubmissionRemoved", cancellationToken),
            await desk.NextAsync("SubmissionRemoved", cancellationToken),
        };
        Assert.All(events, removedEvent => Assert.Equal("expired", removedEvent.GetProperty("reason").GetString()));
        Assert.Equal(
            new[] { received.ToString(), rejected.ToString() }.Order(StringComparer.Ordinal),
            events.Select(removedEvent => removedEvent.GetProperty("submission_id").GetString()!).Order(StringComparer.Ordinal));

        // Prazan zapis odštampanog podneska je obrisan bez događaja: on već nije bio na listi.
        await Task.Delay(SilenceWindow, cancellationToken);
        Assert.Equal(3, desk.Count("SubmissionRemoved"));

        Assert.Equal(fresh.ToString(), (string?)Assert.Single(await Staff.ListAsync(api.Client, token))!["submission_id"]);
        Assert.Equal(0, await cleaner.DeleteExpiredAsync(cancellationToken));
    }

    [Fact]
    public async Task Submission_past_its_deadline_is_hidden_even_before_cleaning_runs()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        await ShiftDeadlineAsync(api, ContractExamples.SubmissionId, -TimeSpan.FromDays(2));

        Assert.Empty(await Staff.ListAsync(api.Client, token));
        using var detail = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/submissions/{ContractExamples.SubmissionId}", token);
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
    }

    [Fact]
    public async Task Cleanup_runs_in_background_every_ten_minutes_by_default()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        var service = Assert.Single(api.Factory.Services.GetServices<IHostedService>().OfType<SubmissionCleanupService>());

        Assert.Equal(TimeSpan.FromMinutes(10), service.Interval);
    }

    private static async Task ShiftDeadlineAsync(RunningApi api, Guid submissionId, TimeSpan shift)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE submissions SET received_at = received_at + {shift}, delete_after = delete_after + {shift} WHERE id = {submissionId}",
            TestContext.Current.CancellationToken);
    }

    private static async Task DrainAsync(DeskConnection desk, string eventName, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await desk.NextAsync(eventName, TestContext.Current.CancellationToken);
        }
    }

    private static async Task<int> CountDocumentsAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SubmissionDocuments.CountAsync(TestContext.Current.CancellationToken);
    }
}
