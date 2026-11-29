using System.Net;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Templates;

/// <summary>
/// mvp-flow-a 3.4: <c>DELETE /api/templates/{id}</c> ne ostavlja proces praznim (spec form-templates, „Brisanje obrasca
/// ne ostavlja proces praznim“), a podnesci koji već čekaju zadržavaju svoje dokumente.
/// </summary>
public sealed class TemplateDeleteTests(PostgresServer server)
{
    [Fact]
    public async Task Only_template_of_a_process_is_not_deleted()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var (processId, templateIds) = await TestData.SeedProcessWithTemplatesAsync(
            api, [("Zahtev", TestData.MappingFor([]))], name: "Zahtev za potvrdu o studiranju");

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/templates/{templateIds[0]}", token);

        var problem = await Staff.ReadAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("template_in_use", (string?)problem["code"]);
        var process = Assert.Single(problem["processes"]!.AsArray());
        Assert.Equal(processId.ToString(), (string?)process!["id"]);
        Assert.Equal("Zahtev za potvrdu o studiranju", (string?)process["name"]);
        using var still = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{templateIds[0]}", token);
        Assert.Equal(HttpStatusCode.OK, still.StatusCode);
    }

    [Fact]
    public async Task One_of_two_templates_is_deleted_and_the_process_keeps_the_other()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var (processId, templateIds) = await TestData.SeedProcessWithTemplatesAsync(
            api, [("Prijava", TestData.MappingFor([])), ("Izjava", TestData.MappingFor([]))], name: "Upis");

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/templates/{templateIds[0]}", token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var process = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/processes/{processId}", token);
        var templates = (await Staff.ReadAsync(process, HttpStatusCode.OK))["templates"]!.AsArray();
        Assert.Equal(templateIds[1].ToString(), (string?)Assert.Single(templates)!["id"]);
        using var deleted = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/templates/{templateIds[0]}", token);
        Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
        using var list = await Staff.SendAsync(api.Client, HttpMethod.Get, "/api/templates", token);
        Assert.Equal(["Izjava"], (await Staff.ReadAsync(list, HttpStatusCode.OK))["templates"]!.AsArray().Select(t => (string)t!["name"]!));
    }

    [Fact]
    public async Task Template_outside_processes_is_deleted()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        var token = await Staff.LoginAsync(api.Client);
        var id = await TestData.AddTemplateAsync(api, "Nacrt", "{}");

        using var response = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/templates/{id}", token);
        using var again = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/templates/{id}", token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task Waiting_submission_keeps_the_document_of_a_deleted_template()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken, FakeAnalyzerHandler.Filling());
        var token = await Staff.LoginAsync(api.Client);
        var fields = ContractExamples.ProcessFields();
        var (_, templateIds) = await TestData.SeedProcessWithTemplatesAsync(
            api,
            [("Prijava", TestData.MappingFor(fields)), ("Izjava", TestData.MappingFor(fields))],
            ContractExamples.ProcessId,
            "Upis na master");
        using (var submitted = await Terminal.SubmitAsync(api.Client, ContractExamples.Submission()))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        using var delete = await Staff.SendAsync(api.Client, HttpMethod.Delete, $"/api/templates/{templateIds[1]}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using var document = await Staff.SendAsync(
            api.Client, HttpMethod.Get, $"/api/submissions/{ContractExamples.SubmissionId}/documents/{templateIds[1]}", token);
        Assert.Equal(HttpStatusCode.OK, document.StatusCode);
        using var detail = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/submissions/{ContractExamples.SubmissionId}", token);
        Assert.Equal(2, (await Staff.ReadAsync(detail, HttpStatusCode.OK))["documents"]!.AsArray().Count);
    }
}
