using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Templates;

/// <summary>
/// mvp-flow-a 3.3: <c>PUT /api/templates/{id}</c> i pravila potvrđenog mapiranja (contracts/staff-api.md; spec
/// form-templates, „Pravila potvrđenog mapiranja“). Mesta upisa se porede sa sačuvanim PDF-om.
/// </summary>
public sealed class TemplateMappingTests(PostgresServer server)
{
    private static readonly byte[] Pdf = TestPdfs.WithFields(TestPdfs.ExampleFieldNames);

    /// <summary>Primer iz contracts/examples/analysis-result.json sa obaveznošću i oznakom koje radnik određuje.</summary>
    private static JsonObject ConfirmedExample()
    {
        var mapping = ContractExamples.Read("analysis-result.json");
        var fields = mapping["fields"]!.AsArray();
        Field(fields, "f4")["required"] = true;
        Field(fields, "f6")["field_slug"] = "svrha";
        Field(fields, "f6")["required"] = false;
        return mapping;
    }

    [Fact]
    public async Task Confirmed_mapping_is_saved_and_template_becomes_confirmed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Prijava", ContractExamples.ReadText("analysis-result.json"), TemplateStatus.Draft, Pdf);
        var mapping = ConfirmedExample();
        mapping["analyzer_version"] = "klijent-ne-odlucuje";

        using var response = await SaveAsync(api, token, id, "  Prijava za upis  ", mapping);

        var template = await Staff.ReadAsync(response, HttpStatusCode.OK);
        Assert.Equal("confirmed", (string?)template["status"]);
        Assert.Equal("Prijava za upis", (string?)template["name"]);
        // Verzija je ona koja je dala predlog (sačuvana uz obrazac), ne ona iz zahteva.
        Assert.Equal("test", (string?)template["mapping"]!["analyzer_version"]);
        Assert.Equal(8, template["mapping"]!["fields"]!.AsArray().Count);
    }

    [Fact]
    public async Task Auto_date_field_needs_no_required_flag()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Prijava", "{}", TemplateStatus.Draft, Pdf);
        var mapping = ConfirmedExample();
        Assert.Null(Field(mapping["fields"]!.AsArray(), "f8")["required"]);

        using var response = await SaveAsync(api, token, id, "Prijava", mapping);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static TheoryData<string, string, string> BrokenFields() => new()
    {
        // field, svojstvo=vrednost (JSON), očekivan razlog
        { "f4", """{"required": null}""", "required_undetermined" },
        { "f1", """{"profile_key": "personal.nepostojeci"}""", "unknown_profile_key" },
        { "f1", """{"type": "number"}""", "type_mismatch" },
        { "f5", """{"options": []}""", "options_missing" },
        { "f5", """{"options": null}""", "options_missing" },
        { "f5", """{"options": [{"value": "a", "label": "A"}, {"value": "a", "label": "B"}]}""", "options_missing" },
        { "f2", """{"options": [{"value": "a", "label": "A"}]}""", "options_not_allowed" },
        { "f6", """{"field_slug": null}""", "field_slug_missing" },
        { "f6", """{"field_slug": "Svrha zahteva"}""", "field_slug_missing" },
        { "f6", """{"field_slug": "studijski_program"}""", "duplicate_field_slug" },
        { "f8", """{"type": "text"}""", "invalid_auto" },
        { "f8", """{"auto_value": null}""", "invalid_auto" },
        { "f2", """{"auto_value": "current_date"}""", "invalid_auto" },
        { "f6", """{"profile_key": "personal.first_name"}""", "profile_key_not_allowed" },
        { "f6", """{"type": "slika"}""", "unsupported_type" },
        { "f6", """{"source": "racunar"}""", "invalid_source" },
        { "f6", """{"label": ""}""", "label_missing" },
        { "f6", """{"napomena": "x"}""", "invalid_field" },
        { "f2", """{"id": "f1"}""", "duplicate_id" },
        { "f3", """{"placement": {"pdf_field_name": "nema_ga"}}""", "pdf_field_missing" },
        { "f3", """{"placement": {"pdf_field_name": "ime"}}""", "duplicate_pdf_field" },
        { "f3", """{"placement": {"x": 1}}""", "invalid_placement" },
    };

    [Theory]
    [MemberData(nameof(BrokenFields))]
    public async Task Broken_field_is_rejected_with_its_reason(string fieldId, string change, string reason)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Prijava", "{}", TemplateStatus.Draft, Pdf);
        var mapping = ConfirmedExample();
        var field = Field(mapping["fields"]!.AsArray(), fieldId);
        foreach (var (key, value) in JsonNode.Parse(change)!.AsObject())
        {
            field[key] = value?.DeepClone();
        }

        using var response = await SaveAsync(api, token, id, "Prijava", mapping);

        var problem = await Staff.ReadAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("invalid_mapping", (string?)problem["code"]);
        var error = Assert.Single(problem["errors"]!.AsArray());
        Assert.Equal(reason, (string?)error!["reason"]);
        Assert.Equal(fieldId == "f2" && reason == "duplicate_id" ? "f1" : fieldId, (string?)error["field_id"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)error["message"]));
        await AssertStillDraftAsync(api, token, id);
    }

    [Fact]
    public async Task Unchanged_proposal_lists_every_undecided_field()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Prijava", "{}", TemplateStatus.Draft, Pdf);

        using var response = await SaveAsync(api, token, id, "Prijava", ContractExamples.Read("analysis-result.json"));

        var errors = (await Staff.ReadAsync(response, HttpStatusCode.UnprocessableEntity))["errors"]!.AsArray();
        Assert.Equal(
            [("f4", "required_undetermined"), ("f6", "field_slug_missing")],
            errors.Select(e => ((string)e!["field_id"]!, (string)e["reason"]!)));
    }

    public static TheoryData<string, string?> PlainPlacements() => new()
    {
        { """{"page": 0, "rect": [50, 100, 300, 120]}""", null },
        { """{"page": 0, "rect": [50, 100, 300, 120], "segments": [[50, 100, 80, 120], [90, 100, 120, 120]]}""", null },
        { """{"page": 1, "rect": [50, 100, 300, 120]}""", "placement_outside_page" },
        { """{"page": 0, "rect": [50, 100, 700, 120]}""", "placement_outside_page" },
        { """{"page": 0, "rect": [50, 100, 300, 120], "segments": [[50, 100, 80, 120], [90, 900, 120, 920]]}""", "placement_outside_page" },
        { """{"page": 0, "rect": [300, 100, 50, 120]}""", "invalid_placement" },
        { """{"placeholder": "{{ime}}"}""", "invalid_placement" },
    };

    [Theory]
    [MemberData(nameof(PlainPlacements))]
    public async Task Plain_pdf_placement_must_be_inside_the_page(string placement, string? reason)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Zahtev", "{}", TemplateStatus.Draft, TestPdfs.Plain((595, 842)));
        var mapping = new JsonObject
        {
            ["document_type"] = "request",
            ["document_name"] = "Zahtev",
            ["analyzer_version"] = "rules-1",
            ["fields"] = new JsonArray(new JsonObject
            {
                ["id"] = "f1",
                ["label"] = "Ime",
                ["type"] = "text",
                ["source"] = "profile",
                ["profile_key"] = "personal.first_name",
                ["required"] = true,
                ["placement"] = JsonNode.Parse(placement),
            }),
        };

        using var response = await SaveAsync(api, token, id, "Zahtev", mapping);

        if (reason is null)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return;
        }

        var error = Assert.Single((await Staff.ReadAsync(response, HttpStatusCode.UnprocessableEntity))["errors"]!.AsArray());
        Assert.Equal(reason, (string?)error!["reason"]);
    }

    public static TheoryData<string> BrokenBodies() => new()
    {
        """{"mapping": {}}""",
        """{"name": "", "mapping": {}}""",
        """{"name": "Prijava"}""",
        """{"name": "Prijava", "mapping": {"document_type": "x", "document_name": "x", "analyzer_version": "x"}}""",
        """{"name": "Prijava", "mapping": [], "visak": 1}""",
    };

    [Theory]
    [MemberData(nameof(BrokenBodies))]
    public async Task Body_without_name_and_mapping_shape_is_invalid_request(string body)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Prijava", "{}", TemplateStatus.Draft, Pdf);

        using var response = await Staff.SendJsonAsync(api.Client, HttpMethod.Put, $"/api/templates/{id}", token, JsonNode.Parse(body)!);

        Assert.Equal("invalid_request", (string?)(await Staff.ReadAsync(response, HttpStatusCode.BadRequest))["code"]);
    }

    [Fact]
    public async Task New_field_in_confirmed_template_shows_up_in_its_process()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var (processId, templateIds) = await TestData.SeedProcessWithTemplatesAsync(api, [("Prijava", TestData.MappingFor([]))]);
        await ReplaceFileAsync(api, templateIds[0], Pdf);

        using var save = await SaveAsync(api, token, templateIds[0], "Prijava", ConfirmedExample());
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);

        using var response = await api.Client.GetAsync($"/api/public/processes/{processId}", cancellationToken);
        var fields = (await Staff.ReadAsync(response, HttpStatusCode.OK))["fields"]!.AsArray();
        Assert.Contains(fields, field => (string?)field!["key"] == "custom.fpn.svrha" && (bool)field["required"]! == false);
    }

    [Fact]
    public async Task Change_that_creates_a_type_conflict_in_a_process_is_refused()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var other = TestData.MappingFor([new("custom.fpn.svrha", "text", "Svrha", false)], "Drugi");
        var (processId, templateIds) = await TestData.SeedProcessWithTemplatesAsync(
            api, [("Prijava", TestData.MappingFor([])), ("Drugi", other)], name: "Upis");
        await ReplaceFileAsync(api, templateIds[0], Pdf);

        // U drugom obrascu je custom.fpn.svrha tekst, a ovde postaje duži tekst (textarea).
        using var response = await SaveAsync(api, token, templateIds[0], "Prijava", ConfirmedExample());

        var problem = await Staff.ReadAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("field_conflict", (string?)problem["code"]);
        Assert.Equal(["custom.fpn.svrha"], problem["keys"]!.AsArray().Select(k => (string)k!));
        Assert.Equal(processId.ToString(), (string?)problem["processes"]![0]!["id"]);
    }

    [Fact]
    public async Task Missing_template_is_not_found()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await SaveAsync(api, token, Guid.CreateVersion7(), "Prijava", ConfirmedExample());

        Assert.Equal("template_not_found", (string?)(await Staff.ReadAsync(response, HttpStatusCode.NotFound))["code"]);
    }

    private static Task<HttpResponseMessage> SaveAsync(RunningApi api, string token, Guid id, string name, JsonObject mapping) =>
        Staff.SendJsonAsync(api.Client, HttpMethod.Put, $"/api/templates/{id}", token, new JsonObject { ["name"] = name, ["mapping"] = mapping });

    private static JsonObject Field(JsonArray fields, string id) => fields.Single(field => (string?)field!["id"] == id)!.AsObject();

    private static async Task AssertStillDraftAsync(RunningApi api, string token, Guid id)
    {
        using var response = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{id}", token);
        Assert.Equal("draft", (string?)(await Staff.ReadAsync(response, HttpStatusCode.OK))["status"]);
    }

    private static async Task ReplaceFileAsync(RunningApi api, Guid templateId, byte[] file)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await db.FormTemplates.FindAsync([templateId], TestContext.Current.CancellationToken);
        template!.OriginalFile = file;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
