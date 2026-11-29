using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Processes;

/// <summary>
/// mvp-flow-a 3.1: <c>GET /api/public/processes/{id}</c> (contracts/phone-api.md; spec processes, „Polja procesa“ i
/// „Javni pristup poljima procesa“) i otkrivanje sukoba tipova.
/// </summary>
public sealed class PublicProcessFieldsTests(PostgresServer server)
{
    private static readonly FieldCatalog Catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);

    [Fact]
    public async Task Example_process_answers_exactly_like_the_contract_example_without_login()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var expected = ContractExamples.Read("process-fields.json");

        using var response = await api.Client.GetAsync($"/api/public/processes/{ContractExamples.ProcessId}", cancellationToken);

        var body = await Staff.ReadAsync(response, HttpStatusCode.OK);
        // Ustanova je ona iz seed-a (id se razlikuje od primera); ostalo je isto kao u primeru.
        Assert.Equal(["v", "process_id", "institution", "name", "fields"], body.Select(property => property.Key));
        Assert.Equal(["id", "slug", "name"], body["institution"]!.AsObject().Select(property => property.Key));
        Assert.Equal("fpn", (string?)body["institution"]!["slug"]);
        Assert.Equal((string?)expected["institution"]!["name"], (string?)body["institution"]!["name"]);
        Assert.True(JsonNode.DeepEquals(expected["fields"], body["fields"]), body["fields"]!.ToJsonString());
        Assert.Equal(1, (int)body["v"]!);
        Assert.Equal(ContractExamples.ProcessId.ToString(), (string?)body["process_id"]);
        Assert.Equal("Upis na master", (string?)body["name"]);
    }

    [Fact]
    public async Task Same_key_in_two_templates_appears_once_and_is_required_if_either_requires_it()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var first = TestData.MappingFor([new("personal.first_name", "text", "Ime", false)], "Prvi");
        var second = TestData.MappingFor(
            [new("personal.first_name", "text", "Ime (drugi obrazac)", true), new("contact.email", "email", "E-pošta", false)], "Drugi");
        var (processId, _) = await TestData.SeedProcessWithTemplatesAsync(api, [("Prvi", first), ("Drugi", second)]);

        using var response = await api.Client.GetAsync($"/api/public/processes/{processId}", cancellationToken);

        var fields = (await Staff.ReadAsync(response, HttpStatusCode.OK))["fields"]!.AsArray();
        Assert.Equal(["personal.first_name", "contact.email"], fields.Select(f => (string)f!["key"]!));
        Assert.True((bool)fields[0]!["required"]!);
        Assert.Equal("Ime", (string?)fields[0]!["label"]);
    }

    [Fact]
    public async Task Ignored_auto_and_draft_fields_are_not_asked_and_custom_keys_carry_the_institution()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var (processId, templateIds) = await TestData.SeedProcessWithTemplatesAsync(
            api, [("Prijava", ContractExamples.ReadText("analysis-result.json")), ("Nacrt", TestData.MappingFor([new("contact.email", "email", "E-pošta", true)]))]);
        await MarkDraftAsync(api, templateIds[1]);

        using var response = await api.Client.GetAsync($"/api/public/processes/{processId}", cancellationToken);

        var keys = (await Staff.ReadAsync(response, HttpStatusCode.OK))["fields"]!.AsArray().Select(f => (string)f!["key"]!).ToList();
        Assert.Contains("custom.fpn.studijski_program", keys);
        Assert.DoesNotContain("contact.email", keys);
        Assert.Equal(5, keys.Count); // bez f6 (bez field_slug), f7 (ignored) i f8 (auto)
    }

    [Fact]
    public async Task Missing_process_is_not_found()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);

        using var response = await api.Client.GetAsync($"/api/public/processes/{Guid.CreateVersion7()}", cancellationToken);

        Assert.Equal("process_not_found", (string?)(await Staff.ReadAsync(response, HttpStatusCode.NotFound))["code"]);
    }

    [Fact]
    public async Task Too_many_requests_from_one_address_are_limited()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(
            server, cancellationToken, overrides: new Dictionary<string, string?> { ["PublicApi:ProcessRequestsPerMinute"] = "2" });
        var path = $"/api/public/processes/{await TestData.SeedExampleProcessAsync(api)}";

        using var first = await api.Client.GetAsync(path, cancellationToken);
        using var second = await api.Client.GetAsync(path, cancellationToken);
        using var third = await api.Client.GetAsync(path, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("rate_limited", (string?)(await Staff.ReadAsync(third, HttpStatusCode.TooManyRequests))["code"]);
        Assert.Equal("application/problem+json", third.Content.Headers.ContentType?.MediaType);
        Assert.Equal("60", third.Headers.RetryAfter?.ToString());

        // Ograničenje važi samo za javnu rutu.
        using var catalog = await api.Client.GetAsync("/api/catalog", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
    }

    [Fact]
    public void Type_conflicts_are_found_per_key()
    {
        var number = TestData.MappingFor([new("custom.fpn.godina", "number", "Godina", false), new("personal.first_name", "text", "Ime", true)]);
        var text = TestData.MappingFor([new("custom.fpn.godina", "text", "Godina", true), new("personal.first_name", "text", "Ime", false)]);

        Assert.Equal(["custom.fpn.godina"], ProcessFields.FindTypeConflicts("fpn", [number, text], Catalog));
        Assert.Empty(ProcessFields.FindTypeConflicts("fpn", [number, number], Catalog));
    }

    private static async Task MarkDraftAsync(RunningApi api, Guid templateId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await db.FormTemplates.FindAsync([templateId], TestContext.Current.CancellationToken);
        template!.Status = TemplateStatus.Draft;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
