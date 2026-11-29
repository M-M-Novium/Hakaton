using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Features.Processes;
using TapNi.Api.Features.Templates;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Pdf;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Persistence;

/// <summary>
/// mvp-flow-a 3.6: demo obrasci i procesi iz <c>samples/</c> posle pokretanja nad praznom bazom (spec processes,
/// „Demo procesi posle pokretanja“); mapiranja su potvrđena i važe za svoje PDF-ove.
/// </summary>
public sealed class DemoFormsSeederTests(PostgresServer server)
{
    private static readonly FieldCatalog Catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);

    private static readonly Dictionary<string, string?> WithDemoForms = new() { ["Seed:DemoForms"] = "true" };

    public static TheoryData<string> Templates() => new(DemoTemplateStems());

    [Theory]
    [MemberData(nameof(Templates))]
    public void Every_demo_mapping_passes_the_confirmation_rules_for_its_pdf(string stem)
    {
        var mapping = JsonNode.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.SamplesDirectory, stem + ".mapping.json")))!.AsObject();
        var layout = PdfFormInspector.Read(File.ReadAllBytes(Path.Combine(RepositoryPaths.SamplesDirectory, stem + ".pdf")));

        Assert.NotNull(layout);
        Assert.True(MappingRules.HasDocumentShape(mapping));
        Assert.Empty(MappingRules.Validate(mapping, Catalog, layout));
        Assert.NotEmpty(ProcessFields.Compute("fpn", [mapping.ToJsonString()], Catalog));
    }

    [Fact]
    public async Task Empty_database_gets_demo_processes_with_confirmed_templates_once()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await server.CreateDatabaseAsync(cancellationToken);

        List<(string Process, string[] Templates)> first;
        await using (var factory = new TapNiApiFactory(database.ConnectionString, WithDemoForms))
        {
            first = await ReadProcessesAsync(factory, cancellationToken);
            using var client = factory.CreateClient();
            foreach (var id in await ProcessIdsAsync(factory, cancellationToken))
            {
                using var fields = await client.GetAsync($"/api/public/processes/{id}", cancellationToken);
                Assert.Equal(HttpStatusCode.OK, fields.StatusCode);
            }
        }

        Assert.Equal(
            ["Odbrana završnog rada", "Prijava teme završnog rada", "Upis u školsku 2026/2027. godinu"],
            first.Select(x => x.Process));
        Assert.All(first, x => Assert.Single(x.Templates));

        await using (var factory = new TapNiApiFactory(database.ConnectionString, WithDemoForms))
        {
            var second = await ReadProcessesAsync(factory, cancellationToken);
            Assert.Equal(first.Select(x => (x.Process, string.Join('|', x.Templates))), second.Select(x => (x.Process, string.Join('|', x.Templates))));
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var templates = await db.FormTemplates.ToListAsync(cancellationToken);
            Assert.Equal(3, templates.Count);
            Assert.All(templates, t => Assert.Equal(TemplateStatus.Confirmed, t.Status));
        }
    }

    private static IEnumerable<string> DemoTemplateStems() =>
        Directory.GetFiles(RepositoryPaths.SamplesDirectory, "*.mapping.json")
            .Select(path => Path.GetFileName(path)[..^".mapping.json".Length])
            .Order();

    private static async Task<List<(string Process, string[] Templates)>> ReadProcessesAsync(TapNiApiFactory factory, CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var processes = await db.Processes
            .OrderBy(x => x.Name)
            .Select(x => new { x.Name, Templates = x.Templates.OrderBy(t => t.Position).Select(t => t.Template.Name).ToList() })
            .ToListAsync(cancellationToken);
        return processes.Select(x => (x.Name, x.Templates.ToArray())).ToList();
    }

    private static async Task<List<Guid>> ProcessIdsAsync(TapNiApiFactory factory, CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Processes.Select(x => x.Id).ToListAsync(cancellationToken);
    }
}
