using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 2.2 i 2.3: dokumenti prihvaćenog podneska prave se pozivom analizatora (<c>POST /fill</c>,
/// contracts/analyzer-api.md), po jedan za svaki obrazac procesa; preuzimanje i ponovni pokušaj
/// (contracts/staff-api.md, „Dokumenti“; spec document-filling).
/// </summary>
public sealed class SubmissionDocumentsTests(PostgresServer server)
{
    private const string Application = "Prijava";
    private const string Statement = "Izjava";
    private const string IgnoredFieldId = "f90";
    private const string AutoFieldId = "f91";

    [Fact]
    public async Task Each_template_gets_a_document_and_a_failed_one_does_not_undo_the_receipt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Filling(StatementFails);
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var (_, templates) = await SeedTwoTemplateProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);

        using var receipt = await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json"));

        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        Assert.Equal(2, analyzer.FillCalls.Count);
        var item = Assert.Single(await Staff.ListAsync(api.Client, token))!;
        Assert.Equal(2, (int)item["document_count"]!);
        Assert.Equal(1, (int)item["failed_document_count"]!);

        var detail = await ReadDetailAsync(api, token);
        var documents = detail["documents"]!.AsArray().Select(document => document!.AsObject()).ToList();
        Assert.Equal(new[] { Application, Statement }, documents.Select(document => (string?)document["name"]));
        Assert.Equal(templates[0].ToString(), (string?)documents[0]["template_id"]);
        Assert.Equal("ready", (string?)documents[0]["status"]);
        Assert.False(documents[0].ContainsKey("error_code"));
        Assert.Equal("failed", (string?)documents[1]["status"]);
        Assert.Equal("field_missing_in_template", (string?)documents[1]["error_code"]);

        using var ready = await GetDocumentAsync(api, token, templates[0]);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal("application/pdf", ready.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", ready.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal($"{Application}.pdf", ready.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Contains("no-store", ready.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(
            FakeAnalyzerHandler.FilledPdf(analyzer.FillCalls.Single(call => (string?)call.Request["document_name"] == Application)),
            await ready.Content.ReadAsByteArrayAsync(cancellationToken));

        using var failed = await GetDocumentAsync(api, token, templates[1]);
        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        var failedProblem = await StaffLoginTests.ReadJsonAsync(failed);
        Assert.Equal("document_failed", (string?)failedProblem["code"]);
        Assert.Equal("field_missing_in_template", (string?)failedProblem["error_code"]);
    }

    [Fact]
    public async Task Retry_makes_the_failed_document_again_without_the_phone()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Filling(StatementFails);
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var (_, templates) = await SeedTwoTemplateProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        // Analizator sada popunjava i drugi obrazac (npr. radnik je ispravio mapiranje).
        analyzer.FillOverride = call => FakeAnalyzerHandler.Pdf(FakeAnalyzerHandler.FilledPdf(call));
        using var retry = await Staff.SendAsync(api.Client, HttpMethod.Post, $"{DocumentPath(templates[1])}/retry", token);

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var document = (await StaffLoginTests.ReadJsonAsync(retry)).AsObject();
        Assert.Equal(templates[1].ToString(), (string?)document["template_id"]);
        Assert.Equal(Statement, (string?)document["name"]);
        Assert.Equal("ready", (string?)document["status"]);
        Assert.False(document.ContainsKey("error_code"));

        // Ponovo poslate vrednosti su iste kao pri prijemu.
        var statementCalls = analyzer.FillCalls.Where(call => (string?)call.Request["document_name"] == Statement).ToList();
        Assert.Equal(2, statementCalls.Count);
        Assert.Equal(statementCalls[0].Request["values"]!.ToJsonString(), statementCalls[1].Request["values"]!.ToJsonString());

        using var download = await GetDocumentAsync(api, token, templates[1]);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(0, (int)(await Staff.ListAsync(api.Client, token))[0]!["failed_document_count"]!);
    }

    [Fact]
    public async Task Fill_request_carries_value_and_text_per_type_and_skips_ignored_and_empty_fields()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Filling();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        await SeedTwoTemplateProcessAsync(api);

        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        var call = analyzer.FillCalls.Single(fill => (string?)fill.Request["document_name"] == Application);
        Assert.Equal(TestData.TemplateFile(Application), call.File);

        // Polja mapiranja su redom polja iz process-fields.json (f1 … f10), plus ignored (f90) i auto (f91).
        AssertValue(call, "f1", "\"Đorđe\"", "Đorđe");
        AssertValue(call, "f4", "\"2002-05-15\"", "15.05.2002.");
        AssertValue(call, "f7", "8.75", "8,75");
        AssertValue(call, "f8", "\"softversko_inzenjerstvo\"", "Softversko inženjerstvo");
        AssertValue(call, "f9", """["email","sms"]""", "E-pošta, SMS");
        AssertValue(call, "f10", "true", "Da");
        Assert.Null(call.Value("f6"));
        Assert.Null(call.Value(IgnoredFieldId));

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, BelgradeTime()).DateTime);
        AssertValue(
            call,
            AutoFieldId,
            $"\"{today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\"",
            today.ToString("dd.MM.yyyy.", CultureInfo.InvariantCulture));

        // Drugi obrazac dobija samo svoja polja, sa svojim id-jevima.
        var statement = analyzer.FillCalls.Single(fill => (string?)fill.Request["document_name"] == Statement);
        Assert.Equal(new[] { "s1", "s2" }, statement.Request["values"]!.AsArray().Select(value => (string?)value!["field_id"]));
    }

    [Fact]
    public async Task Rejected_answer_gets_no_documents_and_analyzer_sees_nothing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Filling();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var (_, templates) = await SeedTwoTemplateProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        var submissionId = Guid.CreateVersion7();

        using (await Terminal.SubmitAsync(api.Client, Terminal.ExampleWith(values => values.Remove("contact.email"), submissionId)))
        {
        }

        Assert.Empty(analyzer.FillCalls);
        Assert.Empty(Assert.Single(await TestData.SubmissionsAsync(api)).Documents);
        using var retry = await Staff.SendAsync(
            api.Client, HttpMethod.Post, $"/api/submissions/{submissionId}/documents/{templates[0]}/retry", token);
        Assert.Equal(HttpStatusCode.NotFound, retry.StatusCode);
        Assert.Equal("document_not_found", (string?)(await StaffLoginTests.ReadJsonAsync(retry))["code"]);
    }

    [Fact]
    public async Task Documents_are_gone_after_print_and_hidden_from_other_desks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var analyzer = FakeAnalyzerHandler.Filling();
        await using var api = await RunningApi.StartAsync(server, cancellationToken, analyzer);
        var (_, templates) = await SeedTwoTemplateProcessAsync(api);
        await TestData.AddSecondDeskAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        var otherToken = await Staff.LoginAsync(api.Client, SecondDesk.Username, SecondDesk.Password);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        using (var foreign = await GetDocumentAsync(api, otherToken, templates[0]))
        {
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        }

        using (await Staff.SendAsync(api.Client, HttpMethod.Post, $"/api/submissions/{ContractExamples.SubmissionId}/printed", token))
        {
        }

        using var afterPrint = await GetDocumentAsync(api, token, templates[0]);
        Assert.Equal(HttpStatusCode.NotFound, afterPrint.StatusCode);
        Assert.Equal("document_not_found", (string?)(await StaffLoginTests.ReadJsonAsync(afterPrint))["code"]);
        using var retry = await Staff.SendAsync(api.Client, HttpMethod.Post, $"{DocumentPath(templates[0])}/retry", token);
        Assert.Equal(HttpStatusCode.NotFound, retry.StatusCode);
    }

    [Fact]
    public async Task Filling_never_writes_values_to_logs()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var logs = new CapturedLogs();
        var analyzer = FakeAnalyzerHandler.Filling(StatementFails);
        await using var api = await RunningApi.StartAsync(
            server, cancellationToken, analyzer, services => services.AddSingleton<ILoggerProvider>(logs));
        var (_, templates) = await SeedTwoTemplateProcessAsync(api);
        var token = await Staff.LoginAsync(api.Client);
        using (await Terminal.SubmitRawAsync(api.Client, ContractExamples.ReadText("submission.json")))
        {
        }

        using (await Staff.SendAsync(api.Client, HttpMethod.Post, $"{DocumentPath(templates[1])}/retry", token))
        {
        }

        Assert.Contains(logs.Entries, entry => entry.Contains("field_missing_in_template", StringComparison.Ordinal));
        foreach (var value in new[] { "Đorđe", "Šćepanović", "9999999999999", "djordje.simulacija", "Softversko inženjerstvo", "15.05.2002." })
        {
            Assert.DoesNotContain(logs.Entries, entry => entry.Contains(value, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// Proces iz primera (isti id, pa se submission.json predaje neizmenjen) sa dva obrasca: „Prijava“ ima sva polja
    /// primera, polje za potpis (<c>ignored</c>) i datum popunjavanja (<c>auto</c>); „Izjava“ ima samo ime i prezime.
    /// </summary>
    private static async Task<(Guid ProcessId, IReadOnlyList<Guid> TemplateIds)> SeedTwoTemplateProcessAsync(RunningApi api)
    {
        var application = JsonNode.Parse(TestData.MappingFor(ContractExamples.ProcessFields(), Application))!.AsObject();
        var fields = application["fields"]!.AsArray();
        fields.Add(new JsonObject
        {
            ["id"] = IgnoredFieldId,
            ["label"] = "Potpis kandidata",
            ["type"] = "text",
            ["source"] = "ignored",
            ["profile_key"] = null,
            ["required"] = null,
            ["placement"] = new JsonObject { ["pdf_field_name"] = "potpis" },
        });
        fields.Add(new JsonObject
        {
            ["id"] = AutoFieldId,
            ["label"] = "Datum",
            ["type"] = "date",
            ["source"] = "auto",
            ["profile_key"] = null,
            ["required"] = null,
            ["auto_value"] = "current_date",
            ["placement"] = new JsonObject { ["pdf_field_name"] = "datum" },
        });

        var statement = JsonNode.Parse(TestData.MappingFor(ContractExamples.ProcessFields().Take(2).ToList(), Statement))!.AsObject();
        foreach (var (field, index) in statement["fields"]!.AsArray().Select((field, index) => (field!.AsObject(), index)))
        {
            field["id"] = $"s{index + 1}";
        }

        return await TestData.SeedProcessWithTemplatesAsync(
            api,
            [(Application, application.ToJsonString()), (Statement, statement.ToJsonString())],
            ContractExamples.ProcessId,
            "Upis na master");
    }

    private static HttpResponseMessage StatementFails(FillCall call) =>
        (string?)call.Request["document_name"] == Statement
            ? FakeAnalyzerHandler.Problem(HttpStatusCode.UnprocessableEntity, "field_missing_in_template")
            : FakeAnalyzerHandler.Pdf(FakeAnalyzerHandler.FilledPdf(call));

    private static void AssertValue(FillCall call, string fieldId, string valueJson, string text)
    {
        var value = call.Value(fieldId);
        Assert.NotNull(value);
        Assert.Equal(valueJson, value["value"]!.ToJsonString(new System.Text.Json.JsonSerializerOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }));
        Assert.Equal(text, (string?)value["text"]);
    }

    private static TimeZoneInfo BelgradeTime() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Belgrade", out var zone) ? zone : TimeZoneInfo.Utc;

    private static string DocumentPath(Guid templateId) =>
        $"/api/submissions/{ContractExamples.SubmissionId}/documents/{templateId}";

    private static Task<HttpResponseMessage> GetDocumentAsync(RunningApi api, string token, Guid templateId) =>
        Staff.SendAsync(api.Client, HttpMethod.Get, DocumentPath(templateId), token);

    private static async Task<JsonNode> ReadDetailAsync(RunningApi api, string token)
    {
        using var response = await Staff.SendAsync(api.Client, HttpMethod.Get, $"/api/submissions/{ContractExamples.SubmissionId}", token);
        response.EnsureSuccessStatusCode();
        return await StaffLoginTests.ReadJsonAsync(response);
    }
}
