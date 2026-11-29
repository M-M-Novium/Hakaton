using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Http;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Processes;

/// <summary>
/// <c>POST /api/processes</c> i <c>PUT /api/processes/{id}</c> (contracts/staff-api.md): naziv i uređen skup
/// potvrđenih obrazaca ustanove, bez sukoba tipova (spec processes). Redosled u <c>template_ids</c> je redosled
/// dokumenata. Identifikator, pa ni QR kod procesa, se izmenom ne menja.
/// </summary>
public static class SaveProcess
{
    private const int MaxBodyBytes = 64 * 1024;
    private const int MaxNameLength = 200;
    private const int MaxTemplates = 50;

    public static async Task<IResult> CreateAsync(
        HttpRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        FieldCatalog catalog,
        IOptions<PublicApiOptions> publicApi,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        if (ReadInput(await JsonBody.ReadObjectAsync(request, MaxBodyBytes, cancellationToken)) is not { } input)
        {
            return ProcessErrors.InvalidRequest();
        }

        if (await ValidateAsync(db, catalog, institutionId, input, null, cancellationToken) is { } error)
        {
            return error;
        }

        var now = DatabaseClock.Now(timeProvider);
        var process = new Process { InstitutionId = institutionId, Name = input.Name, CreatedAt = now, UpdatedAt = now };
        process.Templates.AddRange(input.TemplateIds.Select((templateId, position) =>
            new ProcessTemplate { TemplateId = templateId, Position = position }));
        db.Processes.Add(process);
        if (!await TrySaveAsync(db, cancellationToken))
        {
            return ProcessErrors.ProcessNameTaken();
        }

        var detail = await StaffProcesses.LoadDetailAsync(db, catalog, publicApi.Value, institutionId, process.Id, cancellationToken);
        return TypedResults.Created($"/api/processes/{process.Id}", detail);
    }

    public static async Task<IResult> UpdateAsync(
        Guid id,
        HttpRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        FieldCatalog catalog,
        IOptions<PublicApiOptions> publicApi,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (user.GetInstitutionId() is not { } institutionId)
        {
            return TypedResults.Unauthorized();
        }

        var process = await StaffProcesses.Visible(db, institutionId)
            .Include(x => x.Templates)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (process is null)
        {
            return ProcessErrors.ProcessNotFound();
        }

        if (ReadInput(await JsonBody.ReadObjectAsync(request, MaxBodyBytes, cancellationToken)) is not { } input)
        {
            return ProcessErrors.InvalidRequest();
        }

        if (await ValidateAsync(db, catalog, institutionId, input, id, cancellationToken) is { } error)
        {
            return error;
        }

        // Postojeće veze menjaju samo redosled (ključ veze je proces + obrazac); nove se dodaju, izbačene brišu.
        var positions = input.TemplateIds.Select((templateId, position) => (templateId, position)).ToDictionary();
        foreach (var link in process.Templates.ToList())
        {
            if (positions.Remove(link.TemplateId, out var position))
            {
                link.Position = position;
            }
            else
            {
                process.Templates.Remove(link);
            }
        }

        process.Templates.AddRange(positions.Select(pair => new ProcessTemplate { TemplateId = pair.Key, Position = pair.Value }));
        process.Name = input.Name;
        process.UpdatedAt = DatabaseClock.Now(timeProvider);
        if (!await TrySaveAsync(db, cancellationToken))
        {
            return ProcessErrors.ProcessNameTaken();
        }

        return TypedResults.Ok(await StaffProcesses.LoadDetailAsync(db, catalog, publicApi.Value, institutionId, id, cancellationToken));
    }

    /// <summary>Provere redom iz tabele grešaka u contracts/staff-api.md; <c>null</c> ako je sve u redu.</summary>
    private static async Task<IResult?> ValidateAsync(
        AppDbContext db, FieldCatalog catalog, Guid institutionId, ProcessInput input, Guid? processId, CancellationToken cancellationToken)
    {
        if (input.TemplateIds.Count == 0)
        {
            return ProcessErrors.ProcessNeedsTemplate();
        }

        var templates = await db.FormTemplates
            .AsNoTracking()
            .Where(x => x.InstitutionId == institutionId && x.DeletedAt == null && input.TemplateIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Status, x.Mapping, x.Institution.Slug })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var missing = input.TemplateIds.Where(templateId => !templates.ContainsKey(templateId)).ToList();
        if (missing.Count > 0)
        {
            return ProcessErrors.TemplateNotFound(missing);
        }

        var drafts = input.TemplateIds.Where(templateId => templates[templateId].Status != TemplateStatus.Confirmed).ToList();
        if (drafts.Count > 0)
        {
            return ProcessErrors.TemplateNotConfirmed(drafts);
        }

        var slug = templates[input.TemplateIds[0]].Slug;
        var conflicts = ProcessFields.FindTypeConflicts(slug, input.TemplateIds.Select(templateId => templates[templateId].Mapping), catalog);
        if (conflicts.Count > 0)
        {
            return ProcessErrors.FieldConflict(conflicts);
        }

        var nameTaken = await StaffProcesses.Visible(db, institutionId)
            .AnyAsync(x => x.Name == input.Name && x.Id != processId, cancellationToken);
        return nameTaken ? ProcessErrors.ProcessNameTaken() : null;
    }

    private static ProcessInput? ReadInput(JsonObject? body)
    {
        if (body is null
            || body.Any(property => property.Key is not ("name" or "template_ids"))
            || body["name"] is not JsonValue nameValue || !nameValue.TryGetValue<string>(out var name)
            || name.Trim() is not { Length: > 0 and <= MaxNameLength } trimmed
            || body["template_ids"] is not JsonArray { Count: <= MaxTemplates } ids)
        {
            return null;
        }

        var templateIds = new List<Guid>(ids.Count);
        foreach (var item in ids)
        {
            if (item is not JsonValue value || !value.TryGetValue<string>(out var text)
                || !Guid.TryParse(text, out var templateId) || templateIds.Contains(templateId))
            {
                return null;
            }

            templateIds.Add(templateId);
        }

        return new ProcessInput(trimmed, templateIds);
    }

    /// <summary>Čuva izmene; <c>false</c> ako je naziv u međuvremenu zauzeo drugi proces (jedinstven indeks).</summary>
    private static async Task<bool> TrySaveAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    private sealed record ProcessInput(string Name, IReadOnlyList<Guid> TemplateIds);
}
