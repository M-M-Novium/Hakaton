using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 1.5: <c>POST /api/submissions/{id}/printed</c> i <c>DELETE /api/submissions/{id}</c> trajno brišu
/// vrednosti, sporna polja i dokumente, a ostaje prazan zapis <c>closed</c> (spec submissions, „Brisanje posle
/// štampe“, „Odbacivanje podneska“).
/// </summary>
public sealed class SubmissionClosingTests(PostgresServer server)
{
    [Theory]
    [InlineData("printed")]
    [InlineData("dismissed")]
    public async Task Closing_received_submission_erases_values_and_documents_and_hides_it(string action)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        // Dokument kakav pravi popunjavanje (mvp-flow-a grupa 2), da se vidi da i on nestaje.
        await AddReadyDocumentAsync(api, ContractExamples.SubmissionId);
        var path = $"/api/submissions/{ContractExamples.SubmissionId}";

        using var response = action == "printed"
            ? await Staff.SendAsync(api.Client, HttpMethod.Post, path + "/printed", token)
            : await Staff.SendAsync(api.Client, HttpMethod.Delete, path, token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var row = Assert.Single(await TestData.SubmissionsAsync(api));
        Assert.Equal(SubmissionStatus.Closed, row.Status);
        Assert.Null(row.Data);
        Assert.Null(row.Problems);
        Assert.Empty(row.Documents);
        Assert.DoesNotContain("Đorđe", await TestData.RawSubmissionRowsAsync(api), StringComparison.Ordinal);
        Assert.Equal(0, await CountDocumentsAsync(api));

        Assert.Empty(await Staff.ListAsync(api.Client, token));
        foreach (var (method, routePath) in new[]
        {
            (HttpMethod.Get, path),
            (HttpMethod.Post, path + "/printed"),
            (HttpMethod.Delete, path),
        })
        {
            using var after = await Staff.SendAsync(api.Client, method, routePath, token);
            Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
            Assert.Equal("submission_not_found", (string?)(await StaffLoginTests.ReadJsonAsync(after))["code"]);
        }
    }

    [Fact]
    public async Task Rejected_submission_is_not_printable_but_can_be_dismissed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        var submissionId = Guid.CreateVersion7();
        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(values => values.Remove("contact.email"), submissionId)))
        {
        }

        var path = $"/api/submissions/{submissionId}";

        using var printed = await Staff.SendAsync(api.Client, HttpMethod.Post, path + "/printed", token);
        Assert.Equal(HttpStatusCode.Conflict, printed.StatusCode);
        Assert.Equal("not_printable", (string?)(await StaffLoginTests.ReadJsonAsync(printed))["code"]);
        Assert.Single(await Staff.ListAsync(api.Client, token));

        using var dismissed = await Staff.SendAsync(api.Client, HttpMethod.Delete, path, token);
        Assert.Equal(HttpStatusCode.NoContent, dismissed.StatusCode);
        Assert.Empty(await Staff.ListAsync(api.Client, token));
        var row = Assert.Single(await TestData.SubmissionsAsync(api));
        Assert.Equal(SubmissionStatus.Closed, row.Status);
        Assert.Null(row.Problems);
    }

    [Fact]
    public async Task Terminal_resending_after_print_gets_already_processed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await TestData.SeedExampleProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        var body = ContractExamples.ReadText("submission.json");
        using (await Terminal.SubmitRawAsync(api.Client, body))
        {
        }

        using (await Staff.SendAsync(api.Client, HttpMethod.Post, $"/api/submissions/{ContractExamples.SubmissionId}/printed", token))
        {
        }

        using var again = await Terminal.SubmitRawAsync(api.Client, body);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("submission_closed", (string?)(await StaffLoginTests.ReadJsonAsync(again))["code"]);
        Assert.Null(Assert.Single(await TestData.SubmissionsAsync(api)).Data);
    }

    private static async Task AddReadyDocumentAsync(RunningApi api, Guid submissionId)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var templateId = await db.ProcessTemplates
            .Where(x => x.ProcessId == ContractExamples.ProcessId)
            .Select(x => x.TemplateId)
            .FirstAsync(TestContext.Current.CancellationToken);
        db.SubmissionDocuments.Add(new SubmissionDocument
        {
            SubmissionId = submissionId,
            TemplateId = templateId,
            Status = DocumentStatus.Ready,
            File = "%PDF-1.7 popunjen Đorđe"u8.ToArray(),
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<int> CountDocumentsAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SubmissionDocuments.CountAsync(TestContext.Current.CancellationToken);
    }
}
