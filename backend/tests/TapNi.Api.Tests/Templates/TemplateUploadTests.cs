using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Templates;

/// <summary>
/// mvp-flow-a 3.2: otpremanje obrasca (PDF se čuva kao nacrt sa predlogom analizatora), lista, jedan obrazac, originalni
/// PDF i ponovna analiza (contracts/staff-api.md, „Obrasci“; spec form-templates).
/// </summary>
public sealed class TemplateUploadTests(PostgresServer server)
{
    private static readonly byte[] Pdf = TestPdfs.WithFields(TestPdfs.ExampleFieldNames);

    [Fact]
    public async Task Valid_pdf_is_saved_as_draft_with_the_analyzer_proposal()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Analyzing();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.UploadTemplateAsync(api.Client, token, Pdf, "Prijava za upis.pdf");

        var template = await Staff.ReadAsync(response, HttpStatusCode.Created);
        var id = (string)template["id"]!;
        Assert.Equal($"/api/templates/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("Prijava za upis", (string?)template["name"]);
        Assert.Equal("draft", (string?)template["status"]);
        Assert.Equal("rules-1", (string?)template["analyzer_version"]);
        Assert.Equal(0, (int)template["process_count"]!);
        Assert.True(JsonNode.DeepEquals(ContractExamples.Read("analysis-result.json"), template["mapping"]));
        Assert.Equal(Pdf, Assert.Single(analyzer.AnalyzeCalls));

        using var file = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{id}/file", token);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("application/pdf", file.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", file.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(Pdf, await file.Content.ReadAsByteArrayAsync(cancellationToken));
    }

    [Fact]
    public async Task Name_field_wins_over_file_name()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Analyzing());
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.UploadTemplateAsync(api.Client, token, Pdf, "skenirano.pdf", name: "  Izjava uz upis  ");

        Assert.Equal("Izjava uz upis", (string?)(await Staff.ReadAsync(response, HttpStatusCode.Created))["name"]);
    }

    [Fact]
    public async Task File_that_is_not_pdf_is_rejected_and_nothing_is_saved()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Analyzing();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.UploadTemplateAsync(api.Client, token, "nije PDF"u8.ToArray(), "obrazac.docx");

        Assert.Equal("unsupported_file", (string?)(await Staff.ReadAsync(response, HttpStatusCode.BadRequest))["code"]);
        Assert.Empty(analyzer.AnalyzeCalls);
        Assert.Equal(0, await CountTemplatesAsync(api));
    }

    [Fact]
    public async Task File_over_10_mb_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Analyzing();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var token = await Staff.LoginAsync(api.Client);
        var large = new byte[(10 * 1024 * 1024) + 1];
        "%PDF-1.7"u8.CopyTo(large);

        using var response = await Staff.UploadTemplateAsync(api.Client, token, large);

        Assert.Equal("file_too_large", (string?)(await Staff.ReadAsync(response, HttpStatusCode.BadRequest))["code"]);
        Assert.Empty(analyzer.AnalyzeCalls);
        Assert.Equal(0, await CountTemplatesAsync(api));
    }

    [Fact]
    public async Task Pdf_without_fields_is_rejected_with_the_analyzer_code()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Analyzing(_ => FakeAnalyzerHandler.Problem(HttpStatusCode.UnprocessableEntity, "unreadable_file"));
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.UploadTemplateAsync(api.Client, token, TestPdfs.Plain((595, 842)));

        Assert.Equal("unreadable_file", (string?)(await Staff.ReadAsync(response, HttpStatusCode.UnprocessableEntity))["code"]);
        Assert.Equal(0, await CountTemplatesAsync(api));
    }

    public static TheoryData<string> AnalyzerDown() => new() { "unreachable", "server_error", "garbled" };

    [Theory]
    [MemberData(nameof(AnalyzerDown))]
    public async Task Analyzer_that_does_not_work_means_503_and_nothing_is_saved(string kind)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = kind switch
        {
            "unreachable" => FakeAnalyzerHandler.Unreachable(),
            "server_error" => FakeAnalyzerHandler.Analyzing(_ => FakeAnalyzerHandler.Problem(HttpStatusCode.InternalServerError, "x")),
            _ => FakeAnalyzerHandler.Analyzing(_ => FakeAnalyzerHandler.Analysis(new JsonObject { ["nije"] = "rezultat" })),
        };
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.UploadTemplateAsync(api.Client, token, Pdf);

        Assert.Equal("analyzer_unavailable", (string?)(await Staff.ReadAsync(response, HttpStatusCode.ServiceUnavailable))["code"]);
        Assert.Equal(0, await CountTemplatesAsync(api));
    }

    [Fact]
    public async Task Request_without_file_part_is_invalid()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Analyzing());
        var token = await Staff.LoginAsync(api.Client);

        using var response = await Staff.SendJsonAsync(api.Client, HttpMethod.Post, "/api/templates", token, new JsonObject());

        Assert.Equal("invalid_request", (string?)(await Staff.ReadAsync(response, HttpStatusCode.BadRequest))["code"]);
    }

    [Fact]
    public async Task List_has_templates_of_own_institution_newest_first_without_mapping()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Analyzing());
        var token = await Staff.LoginAsync(api.Client);
        var other = await TestData.AddOtherInstitutionAsync(api);
        await TestData.AddTemplateAsync(api, "Tuđi obrazac", "{}", institutionId: other);
        var (_, templateIds) = await TestData.SeedProcessWithTemplatesAsync(api, [("U procesu", TestData.MappingFor([]))]);
        using (var upload = await Staff.UploadTemplateAsync(api.Client, token, Pdf, "Najnoviji.pdf"))
        {
            Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        }

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Get, "/api/templates", token);

        var templates = (await Staff.ReadAsync(response, HttpStatusCode.OK))["templates"]!.AsArray();
        Assert.Equal(["Najnoviji", "U procesu"], templates.Select(t => (string)t!["name"]!));
        Assert.All(templates, t => Assert.False(t!.AsObject().ContainsKey("mapping")));
        var inProcess = templates[1]!;
        Assert.Equal(templateIds[0].ToString(), (string?)inProcess["id"]);
        Assert.Equal("confirmed", (string?)inProcess["status"]);
        Assert.Equal(1, (int)inProcess["process_count"]!);
    }

    [Fact]
    public async Task Template_of_other_institution_behaves_as_missing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Analyzing());
        var token = await Staff.LoginAsync(api.Client);
        var other = await TestData.AddOtherInstitutionAsync(api);
        var id = await TestData.AddTemplateAsync(api, "Tuđi obrazac", "{}", institutionId: other);

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, $"/api/templates/{id}"),
                     (HttpMethod.Get, $"/api/templates/{id}/file"),
                     (HttpMethod.Post, $"/api/templates/{id}/reanalyze"),
                     (HttpMethod.Delete, $"/api/templates/{id}"),
                 })
        {
            using var response = await Staff.SendAsync(api.Client, method, path, token);
            Assert.Equal("template_not_found", (string?)(await Staff.ReadAsync(response, HttpStatusCode.NotFound))["code"]);
        }
    }

    [Fact]
    public async Task Reanalysis_replaces_the_proposal_and_returns_to_draft()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Analyzing();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Prijava", TestData.MappingFor([]), file: Pdf);
        var newer = ContractExamples.Read("analysis-result.json");
        newer["analyzer_version"] = "rules-2";

        analyzer.AnalyzeOverride = _ => FakeAnalyzerHandler.Analysis(newer);
        using var response = await Staff.SendAsync(api.Client, HttpMethod.Post, $"/api/templates/{id}/reanalyze", token);

        var template = await Staff.ReadAsync(response, HttpStatusCode.OK);
        Assert.Equal("draft", (string?)template["status"]);
        Assert.Equal("rules-2", (string?)template["analyzer_version"]);
        Assert.True(JsonNode.DeepEquals(newer, template["mapping"]));
        Assert.Equal(Pdf, Assert.Single(analyzer.AnalyzeCalls));
    }

    [Fact]
    public async Task Reanalysis_of_template_in_a_process_is_refused_and_changes_nothing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Analyzing();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var token = await Staff.LoginAsync(api.Client);
        var (processId, templateIds) = await TestData.SeedProcessWithTemplatesAsync(api, [("Prijava", TestData.MappingFor([]))], name: "Upis");

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Post, $"/api/templates/{templateIds[0]}/reanalyze", token);

        var problem = await Staff.ReadAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("template_in_use", (string?)problem["code"]);
        Assert.Equal(processId.ToString(), (string?)problem["processes"]![0]!["id"]);
        Assert.Empty(analyzer.AnalyzeCalls);
        using var detail = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{templateIds[0]}", token);
        Assert.Equal("confirmed", (string?)(await Staff.ReadAsync(detail, HttpStatusCode.OK))["status"]);
    }

    [Fact]
    public async Task Failed_reanalysis_keeps_the_saved_mapping()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Unreachable());
        var token = await Staff.LoginAsync(api.Client);
        var mapping = TestData.MappingFor([]);
        var id = await TestData.AddTemplateAsync(api, "Prijava", mapping, TemplateStatus.Draft, Pdf);

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Post, $"/api/templates/{id}/reanalyze", token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var detail = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{id}", token);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(mapping), (await Staff.ReadAsync(detail, HttpStatusCode.OK))["mapping"]));
    }

    private static async Task<int> CountTemplatesAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().FormTemplates.CountAsync(TestContext.Current.CancellationToken);
    }
}
