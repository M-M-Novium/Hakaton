using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 1.4: <c>GET /api/submissions</c> i <c>GET /api/submissions/{id}</c> (contracts/staff-api.md; spec
/// submissions, „Lista podnesaka šaltera“, „Pristup podnesku“, „Odbijen odgovor ne ostavlja lične podatke“).
/// </summary>
public sealed class SubmissionStaffTests(PostgresServer server)
{
    private static readonly string[] ExampleValues =
        ["Đorđe", "Šćepanović", "9999999999999", "2002-05-15", "djordje.simulacija@example.com", "8.75", "softversko_inzenjerstvo"];

    [Fact]
    public async Task List_holds_desk_submissions_oldest_first_without_values()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // Lažni sat polazi od stvarnog vremena, jer se rok tokena osoblja proverava prema stvarnom satu.
        var start = DateTimeOffset.UtcNow;
        var clock = new FakeTimeProvider(new DateTimeOffset(start.UtcTicks - (start.UtcTicks % TimeSpan.TicksPerMillisecond), TimeSpan.Zero));
        await using var api = await RunningApi.StartAsync(
            server, cancellationToken, configureServices: services => services.AddSingleton<TimeProvider>(clock));
        await TestData.SeedExampleProcessAsync(api);
        var deskId = await TestData.SeedDeskIdAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        Assert.Empty(await Staff.ListAsync(api.Client, token));

        // Drugi podnesak nije odbijen zato što prvi još čeka (spec, „Dva podneska zaredom“).
        var older = Guid.CreateVersion7();
        var newer = Guid.CreateVersion7();
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(submissionId: older)))
        {
        }

        clock.Advance(TimeSpan.FromMinutes(2));
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(values => values.Remove("contact.email"), newer)))
        {
        }

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Get, "/api/submissions", token);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        var items = JsonNode.Parse(text)!["submissions"]!.AsArray();

        Assert.Equal(new[] { older.ToString(), newer.ToString() }, items.Select(item => (string?)item!["submission_id"]));
        Assert.Equal(new[] { "received", "rejected" }, items.Select(item => (string?)item!["status"]));
        var first = items[0]!.AsObject();
        Assert.Equal(
            new[] { "submission_id", "desk_id", "status", "process", "received_at", "document_count", "failed_document_count" },
            first.Select(property => property.Key));
        Assert.Equal(deskId.ToString(), (string?)first["desk_id"]);
        Assert.Equal(ContractExamples.ProcessId.ToString(), (string?)first["process"]!["id"]);
        Assert.Equal("Upis na master", (string?)first["process"]!["name"]);
        Assert.Equal(clock.Start, DateTimeOffset.Parse((string)first["received_at"]!));
        // Analizator u testovima ne radi, pa je jedini dokument primljenog podneska neuspeo; odbijen nema dokumente.
        Assert.Equal(1, (int)first["document_count"]!);
        Assert.Equal(1, (int)first["failed_document_count"]!);
        Assert.Equal(0, (int)items[1]!["document_count"]!);
        foreach (var value in ExampleValues)
        {
            Assert.DoesNotContain(value, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Received_submission_shows_values_with_labels_and_display_values_in_field_order()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/submissions/{ContractExamples.SubmissionId}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        var detail = (await StaffLoginTests.ReadJsonAsync(response)).AsObject();
        Assert.Equal(
            new[] { "submission_id", "status", "process", "received_at", "delete_after", "values", "problems", "documents" },
            detail.Select(property => property.Key));
        Assert.Equal("received", (string?)detail["status"]);
        Assert.Equal("Upis na master", (string?)detail["process"]!["name"]);
        Assert.Empty(detail["problems"]!.AsArray());
        var document = Assert.Single(detail["documents"]!.AsArray())!.AsObject();
        Assert.Equal("Obrazac za Upis na master", (string?)document["name"]);
        Assert.Equal("failed", (string?)document["status"]);
        Assert.Equal("analyzer_unavailable", (string?)document["error_code"]);

        var values = detail["values"]!.AsArray().Select(value => value!.AsObject()).ToList();
        Assert.Equal(
            new[]
            {
                "personal.first_name", "personal.last_name", "personal.jmbg", "personal.date_of_birth", "contact.email",
                "education.average_grade", "custom.fpn.studijski_program", "custom.fpn.nacin_obavestavanja", "custom.fpn.saglasnost_obrada",
            },
            values.Select(value => (string?)value["key"]));

        var firstName = values[0];
        Assert.Equal("Ime", (string?)firstName["label"]);
        Assert.Equal("text", (string?)firstName["type"]);
        Assert.Equal("Đorđe", (string?)firstName["value"]);
        Assert.False(firstName.ContainsKey("display_value"));
        Assert.Equal(8.75, (double)values[5]["value"]!);
        Assert.Equal("15.05.2002.", (string?)values[3]["display_value"]);
        Assert.Equal("Softversko inženjerstvo", (string?)values[6]["display_value"]);
        Assert.Equal("E-pošta, SMS", (string?)values[7]["display_value"]);
        Assert.Equal(new[] { "email", "sms" }, values[7]["value"]!.AsArray().Select(item => (string?)item));
        Assert.True((bool)values[8]["value"]!);
        Assert.Equal("Da", (string?)values[8]["display_value"]);
    }

    [Fact]
    public async Task Rejected_submission_shows_only_problem_labels_and_reasons()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        var submissionId = Guid.CreateVersion7();
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(
            values =>
            {
                values["personal.jmbg"] = "123456789012";
                values.Remove("contact.email");
            },
            submissionId)))
        {
        }

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/submissions/{submissionId}", token);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        var detail = JsonNode.Parse(text)!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("rejected", (string?)detail["status"]);
        Assert.Empty(detail["values"]!.AsArray());
        Assert.Empty(detail["documents"]!.AsArray());
        Assert.Equal(
            new[] { "personal.jmbg|JMBG|format", "contact.email|E-pošta|required" },
            detail["problems"]!.AsArray().Select(p => $"{(string?)p!["key"]}|{(string?)p["label"]}|{(string?)p["reason"]}"));
        foreach (var value in ExampleValues.Append("123456789012"))
        {
            Assert.DoesNotContain(value, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Clerk_of_other_desk_does_not_see_the_submission()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        await TestData.AddSecondDeskAsync(api);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        var otherToken = await Staff.LoginAsync(api.Client, SecondDesk.Username, SecondDesk.Password);
        var path = $"/api/submissions/{ContractExamples.SubmissionId}";

        Assert.Empty(await Staff.ListAsync(api.Client, otherToken));
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Delete })
        {
            using var response = await Staff.SendAsync(api.Client, method, path, otherToken);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("submission_not_found", (string?)(await StaffLoginTests.ReadJsonAsync(response))["code"]);
        }

        using var printed = await Staff.SendAsync(api.Client, HttpMethod.Post, path + "/printed", otherToken);
        Assert.Equal(HttpStatusCode.NotFound, printed.StatusCode);

        // Podnesak je i dalje na svom šalteru.
        Assert.Single(await Staff.ListAsync(api.Client, await Staff.LoginAsync(api.Client)));
    }

    [Fact]
    public async Task Unknown_submission_is_not_found()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/submissions/{Guid.NewGuid()}", token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("submission_not_found", (string?)(await StaffLoginTests.ReadJsonAsync(response))["code"]);
    }
}
