using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>
/// Demo obrasci i procesi iz <c>samples/</c> (spec processes, „Demo procesi posle pokretanja“; design.md mvp-flow-a,
/// odluka 8). Idempotentno po nazivu: obrazac ili proces ustanove sa istim nazivom se ne dodaje ponovo, i kad ga je
/// radnik obrisao, a postojeći se ne menjaju. Bez foldera ili spiska demo procesa ne radi ništa.
/// </summary>
public sealed class DemoFormsSeeder(
    AppDbContext db, IOptions<SeedOptions> options, IHostEnvironment environment, TimeProvider timeProvider, ILogger<DemoFormsSeeder> logger)
{
    public const string ManifestFileName = "demo-processes.json";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>Dodaje u <paramref name="institution"/> obrasce i procese koji nedostaju; ne čuva (to radi pozivalac).</summary>
    public async Task AddMissingAsync(Institution institution, CancellationToken cancellationToken)
    {
        if (!options.Value.DemoForms)
        {
            return;
        }

        var directory = Path.Combine(environment.ContentRootPath, options.Value.DemoFormsPath);
        var manifestPath = Path.Combine(directory, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            logger.LogWarning("Demo obrasci nisu dodati: nema {Manifest} u {Directory}.", ManifestFileName, directory);
            return;
        }

        var manifest = JsonSerializer.Deserialize<DemoFormsManifest>(await File.ReadAllTextAsync(manifestPath, cancellationToken), Json)
                       ?? throw new InvalidDataException($"{ManifestFileName} je prazan.");
        var now = DatabaseClock.Now(timeProvider);
        var templates = new Dictionary<string, FormTemplate>(StringComparer.Ordinal);

        foreach (var definition in manifest.Processes)
        {
            var links = new List<ProcessTemplate>();
            foreach (var stem in definition.Templates)
            {
                if (!templates.TryGetValue(stem, out var template))
                {
                    template = await TemplateAsync(institution, directory, stem, now, cancellationToken);
                    templates[stem] = template;
                }

                links.Add(new ProcessTemplate { Template = template, Position = links.Count });
            }

            var exists = await db.Processes.AnyAsync(
                x => x.InstitutionId == institution.Id && x.Name == definition.Name, cancellationToken);
            if (!exists)
            {
                db.Processes.Add(new Process
                {
                    Institution = institution, Name = definition.Name, Templates = links, CreatedAt = now, UpdatedAt = now,
                });
            }
        }
    }

    /// <summary>Postojeći obrazac ustanove sa nazivom iz mapiranja, ili nov potvrđen obrazac iz fajlova.</summary>
    private async Task<FormTemplate> TemplateAsync(
        Institution institution, string directory, string stem, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var mappingText = await File.ReadAllTextAsync(Path.Combine(directory, stem + ".mapping.json"), cancellationToken);
        var mapping = JsonNode.Parse(mappingText)!.AsObject();
        var name = (string)mapping["document_name"]!;

        var existing = await db.FormTemplates.FirstOrDefaultAsync(
            x => x.InstitutionId == institution.Id && x.Name == name, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var template = new FormTemplate
        {
            Institution = institution,
            Name = name,
            OriginalFile = await File.ReadAllBytesAsync(Path.Combine(directory, stem + ".pdf"), cancellationToken),
            Status = TemplateStatus.Confirmed,
            Mapping = mapping.ToJsonString(),
            AnalyzerVersion = (string?)mapping["analyzer_version"],
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.FormTemplates.Add(template);
        return template;
    }
}
