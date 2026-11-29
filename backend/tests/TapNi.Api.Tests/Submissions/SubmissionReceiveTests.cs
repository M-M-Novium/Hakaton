using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TapNi.Api.Features.Processes;
using TapNi.Api.Features.Submissions;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 1.2: <c>POST /api/terminal/submissions</c> (contracts/terminal-api.md; spec submissions, „Prijem
/// odgovora od terminala“, „Odbijen odgovor ne ostavlja lične podatke“, „Lični podaci nisu u logovima“).
/// </summary>
public sealed class SubmissionReceiveTests(PostgresServer server)
{
    [Fact]
    public async Task Contract_example_is_accepted_and_belongs_to_terminal_desk()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var deskId = await TestData.SeedDeskIdAsync(api);

        using var response = await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var receipt = (await StaffLoginTests.ReadJsonAsync(response)).AsObject();
        Assert.Equal(new[] { "status", "submission_id", "received_at", "duplicate" }, receipt.Select(property => property.Key));
        Assert.Equal("accepted", (string?)receipt["status"]);
        Assert.Equal(ContractExamples.SubmissionId.ToString(), (string?)receipt["submission_id"]);
        Assert.False((bool)receipt["duplicate"]!);

        var row = Assert.Single(await TestData.SubmissionsAsync(api));
        Assert.Equal(ContractExamples.SubmissionId, row.Id);
        Assert.Equal(deskId, row.DeskId);
        Assert.Equal(ContractExamples.ProcessId, row.ProcessId);
        Assert.Equal(SubmissionStatus.Received, row.Status);
        Assert.Null(row.Problems);
        Assert.Contains("Đorđe", row.Data, StringComparison.Ordinal);
        Assert.Equal(DateTimeOffset.Parse((string)receipt["received_at"]!), row.ReceivedAt);
        Assert.Equal(row.ReceivedAt + SubmissionRetention.Period, row.DeleteAfter);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nepoznat-kljuc-salter")]
    public async Task Without_valid_desk_key_is_unauthorized_and_nothing_is_saved(string? deskKey)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);

        using var response = await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(), deskKey);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await TestData.SubmissionsAsync(api));
    }

    [Fact]
    public async Task Process_of_other_institution_or_unknown_process_is_not_found()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var otherInstitution = await TestData.AddOtherInstitutionAsync(api);
        var foreignProcess = await TestData.SeedProcessAsync(
            api, [new ProcessField("personal.first_name", "text", "Ime", true)], institutionId: otherInstitution);

        foreach (var processId in new[] { foreignProcess, Guid.NewGuid() })
        {
            var submission = Terminal.ExampleWith(values =>
            {
                values.Clear();
                values["personal.first_name"] = "Đorđe";
            });
            submission["process_id"] = processId.ToString();

            using var response = await Terminal.SubmitAsync(api.Client, submission);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("process_not_found", (string?)(await StaffLoginTests.ReadJsonAsync(response))["code"]);
        }

        Assert.Empty(await TestData.SubmissionsAsync(api));
    }

    public static TheoryData<string> InvalidBodies() =>
    [
        "nije json",
        "[]",
        """{"v":1,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566"}""",
        """{"v":2,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{"personal.first_name":"Đorđe"}}""",
        """{"v":1,"submission_id":"nije-uuid","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{"personal.first_name":"Đorđe"}}""",
        """{"v":1,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{}}""",
        """{"v":1,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{"personal.first_name":null}}""",
        """{"v":1,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{"personal.first_name":""}}""",
        """{"v":1,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{"Ime":"Đorđe"}}""",
        """{"v":1,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{"personal.first_name":{"a":1}}}""",
        """{"v":1,"submission_id":"0193f2a5-2c10-7b4d-8e53-6f7081920314","process_id":"0193f2a4-8a00-7c10-9e00-112233445566","values":{"personal.first_name":"Đorđe"},"desk_id":"x"}""",
    ];

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Body_that_is_not_a_submission_is_invalid_request_and_nothing_is_saved(string body)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);

        using var response = await Terminal.SubmitRawAsync(api.Client, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("invalid_request", (string?)(await StaffLoginTests.ReadJsonAsync(response))["code"]);
        Assert.Empty(await TestData.SubmissionsAsync(api));
    }

    [Fact]
    public async Task Body_over_nfc_limit_is_invalid_request()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var submission = Terminal.ExampleWith(values => values["custom.fpn.napomena"] = new string('a', 70_000));

        using var response = await Terminal.SubmitAsync(api.Client, submission);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await TestData.SubmissionsAsync(api));
    }

    [Fact]
    public async Task Rejected_answer_is_422_with_fields_and_database_keeps_no_values()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var submissionId = Guid.CreateVersion7();
        var submission = Terminal.ExampleWith(
            values =>
            {
                values["personal.jmbg"] = "123456789012";
                values.Remove("contact.email");
                values["document.passport_number"] = "PASOS-0042";
            },
            submissionId);

        using var response = await Terminal.SubmitAsync(api.Client, submission);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        var problem = JsonNode.Parse(text)!;
        Assert.Equal("invalid_submission", (string?)problem["code"]);
        Assert.Equal(submissionId.ToString(), (string?)problem["submission_id"]);
        Assert.Equal(
            new[] { "personal.jmbg:format", "contact.email:required", "document.passport_number:not_requested" },
            problem["fields"]!.AsArray().Select(field => $"{(string?)field!["key"]}:{(string?)field["reason"]}"));
        Assert.All(problem["fields"]!.AsArray(), field => Assert.Equal(2, field!.AsObject().Count));

        var row = Assert.Single(await TestData.SubmissionsAsync(api));
        Assert.Equal(SubmissionStatus.Rejected, row.Status);
        Assert.Null(row.Data);
        Assert.Contains("\"label\"", row.Problems, StringComparison.Ordinal);

        // Nijedna vrednost iz odgovora nije ni u odgovoru terminalu ni u bazi.
        var stored = await TestData.RawSubmissionRowsAsync(api);
        foreach (var value in new[] { "123456789012", "PASOS-0042", "Đorđe", "Šćepanović", "djordje.simulacija" })
        {
            Assert.DoesNotContain(value, text, StringComparison.Ordinal);
            Assert.DoesNotContain(value, stored, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Logs_name_submission_and_field_keys_but_never_values()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var logs = new CapturedLogs();
        await using var api = await RunningApi.StartAsync(
            server, cancellationToken, configureServices: services => services.AddSingleton<ILoggerProvider>(logs));
        await TestData.SeedExampleProcessAsync(api);
        var rejectedId = Guid.CreateVersion7();
        var acceptedId = Guid.CreateVersion7();

        using var rejected = await Terminal.SubmitAsync(
            api.Client, Terminal.ExampleWith(values => values["personal.jmbg"] = "123456789012", rejectedId));
        using var accepted = await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(submissionId: acceptedId));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var entries = logs.Entries;
        Assert.Contains(entries, entry => entry.Contains(rejectedId.ToString(), StringComparison.Ordinal)
            && entry.Contains("personal.jmbg", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Contains(acceptedId.ToString(), StringComparison.Ordinal));
        foreach (var value in new[] { "123456789012", "9999999999999", "Đorđe", "Šćepanović", "djordje.simulacija", "softversko_inzenjerstvo" })
        {
            Assert.DoesNotContain(entries, entry => entry.Contains(value, StringComparison.Ordinal));
        }
    }
}
