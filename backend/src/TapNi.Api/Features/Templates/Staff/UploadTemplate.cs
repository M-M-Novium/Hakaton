using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Templates;

/// <summary>
/// Otpremanje obrasca i ponovna analiza (contracts/staff-api.md, „POST /api/templates“; design.md mvp-flow-a,
/// odluka 8): PDF se proverava, prosleđuje analizatoru i čuva kao nacrt sa predlogom mapiranja. Ako analiza ne uspe,
/// ništa se ne čuva i ništa se ne menja. Fajl je nepouzdan ulaz: samo se čita i prosleđuje.
/// </summary>
public static class UploadTemplate
{
    private const string DefaultName = "Obrazac";

    public static async Task<IResult> UploadAsync(
        HttpRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        AnalyzerClient analyzer,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        if (request.ContentLength > TemplateLimits.MaxRequestBytes)
        {
            return TemplateErrors.FileTooLarge();
        }

        if (!request.HasFormContentType)
        {
            return TemplateErrors.InvalidRequest("Očekuje se multipart/form-data sa delom file (PDF) i opciono name.");
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return TemplateErrors.FileTooLarge();
        }
        catch (Exception exception) when (exception is InvalidDataException or BadHttpRequestException or IOException)
        {
            return TemplateErrors.InvalidRequest("Telo zahteva nije ispravan multipart/form-data.");
        }

        if (form.Files.GetFile("file") is not { } file)
        {
            return TemplateErrors.InvalidRequest("Zahtev nema deo file sa PDF obrascem.");
        }

        if (file.Length > TemplateLimits.MaxFileBytes)
        {
            return TemplateErrors.FileTooLarge();
        }

        var pdf = await ReadAllAsync(file, cancellationToken);
        if (!pdf.AsSpan().StartsWith("%PDF-"u8))
        {
            return TemplateErrors.UnsupportedFile();
        }

        var analysis = await analyzer.AnalyzeAsync(pdf, cancellationToken);
        if (analysis.Mapping is not { } mapping)
        {
            return TemplateErrors.AnalysisFailed(analysis.ErrorCode!);
        }

        var now = DatabaseClock.Now(timeProvider);
        var template = new FormTemplate
        {
            InstitutionId = institutionId,
            Name = NameFor(form["name"].ToString(), file.FileName),
            OriginalFile = pdf,
            Status = TemplateStatus.Draft,
            Mapping = mapping.ToJsonString(),
            AnalyzerVersion = VersionOf(mapping),
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.FormTemplates.Add(template);
        await db.SaveChangesAsync(cancellationToken);

        var detail = await StaffTemplates.LoadDetailAsync(db, template.Id, institutionId, cancellationToken);
        return TypedResults.Created($"/api/templates/{template.Id}", detail);
    }

    /// <summary>
    /// Ponovna analiza sačuvanog PDF-a: predlog zamenjuje mapiranje i obrazac je ponovo nacrt. Obrazac koji je u
    /// nekom procesu se ne vraća u nacrt (proces bi izgubio njegova polja): <c>409 template_in_use</c>.
    /// </summary>
    public static async Task<IResult> ReanalyzeAsync(
        Guid id,
        ClaimsPrincipal user,
        AppDbContext db,
        AnalyzerClient analyzer,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var template = await StaffTemplates.Visible(db, institutionId).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (template is null)
        {
            return TemplateErrors.TemplateNotFound();
        }

        var processes = await ProcessesOfAsync(db, id, cancellationToken);
        if (processes.Count > 0)
        {
            return TemplateErrors.TemplateInUse(processes,
                "Obrazac je u procesu; ponovna analiza bi ga vratila u nacrt. Prvo ga ukloni iz tih procesa.");
        }

        var analysis = await analyzer.AnalyzeAsync(template.OriginalFile, cancellationToken);
        if (analysis.Mapping is not { } mapping)
        {
            return TemplateErrors.AnalysisFailed(analysis.ErrorCode!);
        }

        template.Mapping = mapping.ToJsonString();
        template.AnalyzerVersion = VersionOf(mapping);
        template.Status = TemplateStatus.Draft;
        template.UpdatedAt = DatabaseClock.Now(timeProvider);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(await StaffTemplates.LoadDetailAsync(db, id, institutionId, cancellationToken));
    }

    /// <summary>Procesi (koji nisu obrisani) u kojima je obrazac, po nazivu.</summary>
    internal static Task<List<TemplateProcess>> ProcessesOfAsync(AppDbContext db, Guid templateId, CancellationToken cancellationToken) =>
        db.ProcessTemplates
            .Where(x => x.TemplateId == templateId && x.Process.DeletedAt == null)
            .OrderBy(x => x.Process.Name)
            .Select(x => new TemplateProcess(x.ProcessId, x.Process.Name))
            .ToListAsync(cancellationToken);

    private static async Task<byte[]> ReadAllAsync(IFormFile file, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream((int)file.Length);
        await using var stream = file.OpenReadStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    /// <summary>Naziv iz polja <c>name</c>, inače naziv fajla bez nastavka <c>.pdf</c>.</summary>
    private static string NameFor(string? name, string? fileName)
    {
        var candidate = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(fileName ?? string.Empty) : name;
        candidate = candidate.Trim();
        if (candidate.Length == 0)
        {
            return DefaultName;
        }

        return candidate.Length <= TemplateLimits.MaxNameLength ? candidate : candidate[..TemplateLimits.MaxNameLength].TrimEnd();
    }

    private static string? VersionOf(JsonObject mapping) =>
        mapping["analyzer_version"] is JsonValue value && value.TryGetValue<string>(out var version) && version.Length is > 0 and <= 64
            ? version
            : null;
}
