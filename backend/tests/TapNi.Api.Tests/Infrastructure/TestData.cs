using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// Podaci koje bi napravili obrasci i procesi (mvp-flow-a grupa 3, uloga 2), upisani direktno u bazu: proces sa
/// potvrđenim obrascima, drugi šalter i druga ustanova.
/// </summary>
public static class TestData
{
    /// <summary>
    /// Proces iz contracts/examples/process-fields.json (isti id i polja), sa jednim potvrđenim obrascem, u ustanovi
    /// iz seed-a. Primer <c>submission.json</c> se zato predaje neizmenjen.
    /// </summary>
    public static Task<Guid> SeedExampleProcessAsync(RunningApi api) =>
        SeedProcessAsync(api, ContractExamples.ProcessFields(), ContractExamples.ProcessId, "Upis na master");

    /// <summary>Proces sa jednim potvrđenim obrascem čije mapiranje daje tačno zadata polja.</summary>
    public static async Task<Guid> SeedProcessAsync(
        RunningApi api, IReadOnlyList<ProcessField> fields, Guid? processId = null, string name = "Proces", Guid? institutionId = null) =>
        (await SeedProcessWithTemplatesAsync(api, [($"Obrazac za {name}", MappingFor(fields, name))], processId, name, institutionId)).ProcessId;

    /// <summary>
    /// Proces sa potvrđenim obrascima zadatim redom (naziv i mapiranje). Originalni PDF svakog obrasca je
    /// <see cref="TemplateFile"/> sa nazivom obrasca.
    /// </summary>
    public static async Task<(Guid ProcessId, IReadOnlyList<Guid> TemplateIds)> SeedProcessWithTemplatesAsync(
        RunningApi api,
        IReadOnlyList<(string Name, string Mapping)> templates,
        Guid? processId = null,
        string name = "Proces",
        Guid? institutionId = null)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var institution = institutionId is { } id
            ? await db.Institutions.SingleAsync(x => x.Id == id, TestContext.Current.CancellationToken)
            : await db.Institutions.SingleAsync(x => x.Slug == "fpn", TestContext.Current.CancellationToken);

        var process = new Process { Id = processId ?? Guid.CreateVersion7(), Institution = institution, Name = name };
        var created = new List<FormTemplate>();
        foreach (var (templateName, mapping) in templates)
        {
            var template = new FormTemplate
            {
                Institution = institution,
                Name = templateName,
                OriginalFile = TemplateFile(templateName),
                Status = TemplateStatus.Confirmed,
                Mapping = mapping,
                AnalyzerVersion = "test",
            };
            created.Add(template);
            process.Templates.Add(new ProcessTemplate { Template = template, Position = created.Count - 1 });
        }

        db.Add(process);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (process.Id, created.Select(template => template.Id).ToList());
    }

    /// <summary>Obrazac ustanove iz seed-a (ili zadate) upisan direktno u bazu; vraća njegov id.</summary>
    public static async Task<Guid> AddTemplateAsync(
        RunningApi api, string name, string mapping, TemplateStatus status = TemplateStatus.Confirmed, byte[]? file = null, Guid? institutionId = null)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var institution = institutionId ?? (await db.Institutions.SingleAsync(x => x.Slug == "fpn", TestContext.Current.CancellationToken)).Id;
        var template = new FormTemplate
        {
            InstitutionId = institution,
            Name = name,
            OriginalFile = file ?? TemplateFile(name),
            Status = status,
            Mapping = mapping,
            AnalyzerVersion = "test",
        };
        db.Add(template);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return template.Id;
    }

    /// <summary>Lažan „prazan obrazac“: dovoljno da se vidi koji fajl je poslat analizatoru.</summary>
    public static byte[] TemplateFile(string templateName) => System.Text.Encoding.UTF8.GetBytes($"%PDF-1.7 prazan obrazac: {templateName}");

    /// <summary>
    /// Potvrđeno mapiranje (contracts/schemas/analysis-result.schema.json) iz kog <see cref="ProcessFields.Compute"/>
    /// daje zadata polja: <c>custom.&lt;ustanova&gt;.&lt;slug&gt;</c> je ručni unos, ostalo su ključevi profila.
    /// </summary>
    public static string MappingFor(IReadOnlyList<ProcessField> fields, string documentName = "Obrazac") =>
        new JsonObject
        {
            ["document_type"] = "test",
            ["document_name"] = documentName,
            ["analyzer_version"] = "test",
            ["fields"] = new JsonArray(fields.Select((field, index) =>
            {
                var custom = field.Key.StartsWith("custom.", StringComparison.Ordinal);
                return (JsonNode)new JsonObject
                {
                    ["id"] = $"f{index + 1}",
                    ["label"] = field.Label,
                    ["type"] = field.Type,
                    ["source"] = custom ? "manual" : "profile",
                    ["profile_key"] = custom ? null : field.Key,
                    ["field_slug"] = custom ? field.Key.Split('.')[2] : null,
                    ["required"] = field.Required,
                    ["options"] = field.Options is null
                        ? null
                        : new JsonArray(field.Options.Select(option => (JsonNode)new JsonObject
                        {
                            ["value"] = option.Value,
                            ["label"] = option.Label,
                        }).ToArray()),
                    ["placement"] = new JsonObject { ["pdf_field_name"] = $"polje_{index + 1}" },
                };
            }).ToArray()),
        }.ToJsonString();

    /// <summary>Druga ustanova (bez šaltera); vraća njen id.</summary>
    public static async Task<Guid> AddOtherInstitutionAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var institution = new Institution { Slug = "druga", Name = "Druga ustanova (simulacija)" };
        db.Add(institution);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return institution.Id;
    }

    /// <summary>Drugi šalter iste ustanove sa sopstvenim radnikom i ključem (seed pravi samo jedan).</summary>
    public static async Task<SecondDesk> AddSecondDeskAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<StaffUser>>();
        var institution = await db.Institutions.SingleAsync(x => x.Slug == "fpn", TestContext.Current.CancellationToken);

        var desk = new Desk
        {
            Institution = institution,
            Name = "Šalter 2",
            DeskKeyHash = DeskKeyHasher.Hash(SecondDesk.Key),
        };
        var clerk = new StaffUser
        {
            Institution = institution,
            Desk = desk,
            Username = SecondDesk.Username,
            DisplayName = "Radnik šaltera 2 (simulacija)",
            Role = StaffRole.Clerk,
        };
        clerk.PasswordHash = hasher.HashPassword(clerk, SecondDesk.Password);
        db.AddRange(desk, clerk);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SecondDesk(desk.Id);
    }

    /// <summary>Šalter iz seed-a (jedini dok test ne doda drugi).</summary>
    public static async Task<Guid> SeedDeskIdAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var keyHash = DeskKeyHasher.Hash(TapNiApiFactory.DeskKey);
        return await db.Desks.Where(x => x.DeskKeyHash == keyHash).Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Podnesci u bazi, sa dokumentima, bez praćenja.</summary>
    public static async Task<List<Submission>> SubmissionsAsync(RunningApi api)
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Submissions.AsNoTracking().Include(x => x.Documents).ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Ceo red podneska kako ga vidi baza (tekst), da test proveri da u njemu nema nijedne vrednosti.</summary>
    public static async Task<string> RawSubmissionRowsAsync(RunningApi api)
    {
        await using var connection = new Npgsql.NpgsqlConnection(api.Database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new Npgsql.NpgsqlCommand(
            "SELECT coalesce(string_agg(row_to_json(s)::text, E'\\n'), '') FROM submissions s", connection);
        return (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
