using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Processes;

/// <summary>
/// mvp-flow-a 3.5: procesi ustanove (contracts/staff-api.md, „Procesi“; spec processes): bar jedan obrazac, samo
/// potvrđeni, redosled, sukob tipova, isti obrazac u dva procesa, brisanje i stalan QR kod.
/// </summary>
public sealed partial class ProcessesTests(PostgresServer server)
{
    private static readonly ProcessField FirstName = new("personal.first_name", "text", "Ime", true);
    private static readonly ProcessField Year = new("custom.fpn.godina", "number", "Godina", false);

    [Fact]
    public async Task New_process_lists_its_two_templates_in_the_given_order()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var prijava = await TestData.AddTemplateAsync(api, "Prijava", TestData.MappingFor([FirstName]));
        var izjava = await TestData.AddTemplateAsync(api, "Izjava", TestData.MappingFor([FirstName, Year]));

        using var response = await SaveAsync(api, token, null, "  Upis na master  ", izjava, prijava);

        var process = await Staff.ReadAsync(response, HttpStatusCode.Created);
        var id = (string)process["id"]!;
        Assert.Equal($"/api/processes/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("Upis na master", (string?)process["name"]);
        Assert.Equal([izjava.ToString(), prijava.ToString()], process["templates"]!.AsArray().Select(t => (string)t!["id"]!));
        Assert.Equal(["Izjava", "Prijava"], process["templates"]!.AsArray().Select(t => (string)t!["name"]!));
        Assert.Equal(2, (int)process["field_count"]!);
        Assert.Equal(["personal.first_name", "custom.fpn.godina"], process["fields"]!.AsArray().Select(f => (string)f!["key"]!));
        Assert.Equal($"tapni://process?v=1&u=http%3A%2F%2Flocalhost%3A8080&p={id}", (string?)process["qr_text"]);
        AssertQrTextFollowsSchema((string)process["qr_text"]!, Guid.Parse(id));
    }

    [Fact]
    public async Task Update_changes_name_and_templates_but_not_the_qr_code()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var first = await TestData.AddTemplateAsync(api, "Prvi", TestData.MappingFor([FirstName]));
        var second = await TestData.AddTemplateAsync(api, "Drugi", TestData.MappingFor([]));
        var third = await TestData.AddTemplateAsync(api, "Treći", TestData.MappingFor([Year]));
        var created = await Staff.ReadAsync(await SaveAsync(api, token, null, "Upis", first, second), HttpStatusCode.Created);
        var id = Guid.Parse((string)created["id"]!);

        using var response = await SaveAsync(api, token, id, "Upis na master", third, first, second);

        var process = await Staff.ReadAsync(response, HttpStatusCode.OK);
        Assert.Equal("Upis na master", (string?)process["name"]);
        Assert.Equal([third.ToString(), first.ToString(), second.ToString()], process["templates"]!.AsArray().Select(t => (string)t!["id"]!));
        Assert.Equal((string?)created["qr_text"], (string?)process["qr_text"]);
        Assert.Equal(["custom.fpn.godina", "personal.first_name"], process["fields"]!.AsArray().Select(f => (string)f!["key"]!));

        using var dropped = await SaveAsync(api, token, id, "Upis na master", second);
        Assert.Equal([second.ToString()], (await Staff.ReadAsync(dropped, HttpStatusCode.OK))["templates"]!.AsArray().Select(t => (string)t!["id"]!));
    }

    [Fact]
    public async Task Process_without_templates_is_refused()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await SaveAsync(api, token, null, "Upis");

        Assert.Equal("process_needs_template", (string?)(await Staff.ReadAsync(response, HttpStatusCode.UnprocessableEntity))["code"]);
    }

    [Fact]
    public async Task Draft_template_cannot_enter_a_process()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var confirmed = await TestData.AddTemplateAsync(api, "Potvrđen", TestData.MappingFor([FirstName]));
        var draft = await TestData.AddTemplateAsync(api, "Nacrt", TestData.MappingFor([FirstName]), TemplateStatus.Draft);

        using var response = await SaveAsync(api, token, null, "Upis", confirmed, draft);

        var problem = await Staff.ReadAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("template_not_confirmed", (string?)problem["code"]);
        Assert.Equal([draft.ToString()], problem["template_ids"]!.AsArray().Select(t => (string)t!));
    }

    [Fact]
    public async Task Template_of_other_institution_or_missing_is_not_found()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var other = await TestData.AddOtherInstitutionAsync(api);
        var foreign = await TestData.AddTemplateAsync(api, "Tuđi", TestData.MappingFor([]), institutionId: other);
        var missing = Guid.CreateVersion7();

        using var response = await SaveAsync(api, token, null, "Upis", foreign, missing);

        var problem = await Staff.ReadAsync(response, HttpStatusCode.NotFound);
        Assert.Equal("template_not_found", (string?)problem["code"]);
        Assert.Equal([foreign.ToString(), missing.ToString()], problem["template_ids"]!.AsArray().Select(t => (string)t!));
    }

    [Fact]
    public async Task Same_key_with_two_types_is_a_conflict()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var number = await TestData.AddTemplateAsync(api, "Broj", TestData.MappingFor([Year]));
        var text = await TestData.AddTemplateAsync(api, "Tekst", TestData.MappingFor([Year with { Type = "text" }]));

        using var response = await SaveAsync(api, token, null, "Upis", number, text);

        var problem = await Staff.ReadAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("field_conflict", (string?)problem["code"]);
        Assert.Equal(["custom.fpn.godina"], problem["keys"]!.AsArray().Select(k => (string)k!));
    }

    [Fact]
    public async Task Same_template_can_be_in_two_processes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var shared = await TestData.AddTemplateAsync(api, "Zajednički", TestData.MappingFor([FirstName]));

        using var first = await SaveAsync(api, token, null, "Upis", shared);
        using var second = await SaveAsync(api, token, null, "Potvrda", shared);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        using var list = await Staff.SendAsync(api.Client, HttpMethod.Get, "/api/processes", token);
        var processes = (await Staff.ReadAsync(list, HttpStatusCode.OK))["processes"]!.AsArray();
        Assert.Equal(["Potvrda", "Upis"], processes.Select(p => (string)p!["name"]!));
        Assert.All(processes, p => Assert.False(p!.AsObject().ContainsKey("fields")));
        using var template = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{shared}", token);
        Assert.Equal(2, (int)(await Staff.ReadAsync(template, HttpStatusCode.OK))["process_count"]!);
    }

    [Fact]
    public async Task Name_must_be_unique_among_existing_processes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var template = await TestData.AddTemplateAsync(api, "Obrazac", TestData.MappingFor([FirstName]));
        var created = await Staff.ReadAsync(await SaveAsync(api, token, null, "Upis", template), HttpStatusCode.Created);

        using var duplicate = await SaveAsync(api, token, null, "Upis", template);
        Assert.Equal("process_name_taken", (string?)(await Staff.ReadAsync(duplicate, HttpStatusCode.Conflict))["code"]);

        // Obrisan proces ne zauzima naziv.
        using var delete = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/processes/{created["id"]}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var again = await SaveAsync(api, token, null, "Upis", template);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task Deleted_process_is_gone_but_its_templates_stay()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var template = await TestData.AddTemplateAsync(api, "Obrazac", TestData.MappingFor([FirstName]));
        var id = (string)(await Staff.ReadAsync(await SaveAsync(api, token, null, "Upis", template), HttpStatusCode.Created))["id"]!;

        using var delete = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/processes/{id}", token);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var list = await Staff.SendAsync(api.Client, HttpMethod.Get, "/api/processes", token);
        Assert.Empty((await Staff.ReadAsync(list, HttpStatusCode.OK))["processes"]!.AsArray());
        using var detail = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/processes/{id}", token);
        Assert.Equal("process_not_found", (string?)(await Staff.ReadAsync(detail, HttpStatusCode.NotFound))["code"]);
        using var publicFields = await api.Client.GetAsync($"/api/public/processes/{id}", cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, publicFields.StatusCode);
        using var templateDetail = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{template}", token);
        Assert.Equal(0, (int)(await Staff.ReadAsync(templateDetail, HttpStatusCode.OK))["process_count"]!);
    }

    [Fact]
    public async Task Waiting_submission_of_a_deleted_process_stays_until_printed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        await TestData.SeedExampleProcessAsync(api);
        using (var submitted = await Terminal.SubmitAsync(api.Client, ContractExamples.Submission()))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        using var delete = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/processes/{ContractExamples.ProcessId}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using var detail = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/submissions/{ContractExamples.SubmissionId}", token);
        Assert.Equal("Upis na master", (string?)(await Staff.ReadAsync(detail, HttpStatusCode.OK))["process"]!["name"]);
        using var resent = await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(submissionId: Guid.CreateVersion7()));
        Assert.Equal("process_not_found", (string?)(await Staff.ReadAsync(resent, HttpStatusCode.NotFound))["code"]);
        using var printed = await Staff.SendAsync(api.Client, HttpMethod.Post, $"/api/submissions/{ContractExamples.SubmissionId}/printed", token);
        Assert.Equal(HttpStatusCode.NoContent, printed.StatusCode);
    }

    [Fact]
    public async Task Process_of_other_institution_behaves_as_missing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var other = await TestData.AddOtherInstitutionAsync(api);
        var foreign = await TestData.SeedProcessAsync(api, [FirstName], name: "Tuđi", institutionId: other);
        var template = await TestData.AddTemplateAsync(api, "Obrazac", TestData.MappingFor([FirstName]));

        using var get = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/processes/{foreign}", token);
        using var put = await SaveAsync(api, token, foreign, "Moj", template);
        using var delete = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/processes/{foreign}", token);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    public static TheoryData<string> BrokenBodies() => new()
    {
        """{"template_ids": []}""",
        """{"name": "  ", "template_ids": []}""",
        """{"name": "Upis"}""",
        """{"name": "Upis", "template_ids": ["nije-uuid"]}""",
        """{"name": "Upis", "template_ids": "0193f2a4-8b00-7d20-8f00-aabbccddeeff"}""",
        """{"name": "Upis", "template_ids": ["0193f2a4-8b00-7d20-8f00-aabbccddeeff", "0193f2a4-8b00-7d20-8f00-aabbccddeeff"]}""",
        """{"name": "Upis", "template_ids": [], "visak": true}""",
    };

    [Theory]
    [MemberData(nameof(BrokenBodies))]
    public async Task Broken_body_is_invalid_request(string body)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.SendJsonAsync(api.Client, HttpMethod.Post, "/api/processes", token, JsonNode.Parse(body)!);

        Assert.Equal("invalid_request", (string?)(await Staff.ReadAsync(response, HttpStatusCode.BadRequest))["code"]);
    }

    /// <summary>Isto što proverava contracts/schemas/qr-payload.schema.json, nad raščlanjenim tekstom.</summary>
    private static void AssertQrTextFollowsSchema(string qrText, Guid processId)
    {
        var match = QrTextRegex().Match(qrText);
        Assert.True(match.Success, qrText);
        Assert.Matches(@"^https?://[^\s/?#]+$", Uri.UnescapeDataString(match.Groups["u"].Value));
        Assert.Equal(processId, Guid.Parse(match.Groups["p"].Value));
    }

    private static Task<HttpResponseMessage> SaveAsync(RunningApi api, string token, Guid? id, string name, params Guid[] templateIds) =>
        Staff.SendJsonAsync(
            api.Client,
            id is null ? HttpMethod.Post : HttpMethod.Put,
            id is null ? "/api/processes" : $"/api/processes/{id}",
            token,
            new JsonObject
            {
                ["name"] = name,
                ["template_ids"] = new JsonArray(templateIds.Select(templateId => (JsonNode)templateId.ToString()).ToArray()),
            });

    [GeneratedRegex("^tapni://process\\?v=1&u=(?<u>[^&]+)&p=(?<p>[0-9a-f-]{36})$")]
    private static partial Regex QrTextRegex();
}
