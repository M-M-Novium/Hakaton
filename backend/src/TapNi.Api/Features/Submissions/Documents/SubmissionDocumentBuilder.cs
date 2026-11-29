using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Analyzer;
using TapNi.Api.Infrastructure.Pdf;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Pravi dokumente prihvaćenog podneska: po jedan za svaki potvrđen obrazac procesa, redom kao u procesu
/// (design.md mvp-flow-a, odluka 6). Neuspeh jednog dokumenta se beleži uz taj dokument (<c>failed</c> i kod greške)
/// i ne poništava prijem; radnik ga pravi ponovo (<see cref="RebuildAsync"/>).
/// </summary>
public sealed class SubmissionDocumentBuilder(
    AppDbContext db, IPdfFormFiller filler, TimeProvider timeProvider, ILogger<SubmissionDocumentBuilder> logger)
{
    /// <summary>Datum na dokumentu je datum u Srbiji, i kad server radi u UTC-u.</summary>
    private static readonly TimeZoneInfo DocumentTimeZone =
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Belgrade", out var zone) ? zone : TimeZoneInfo.Utc;

    /// <summary>Dokumenti za tek primljen podnesak; vraća napravljene stavke (i neuspele).</summary>
    public async Task<IReadOnlyList<SubmissionDocument>> BuildAllAsync(
        Guid submissionId, Guid processId, JsonArray storedValues, CancellationToken cancellationToken)
    {
        var templates = await TemplatesOf(processId).ToListAsync(cancellationToken);
        var documents = new List<SubmissionDocument>();
        foreach (var template in templates)
        {
            var document = new SubmissionDocument { SubmissionId = submissionId, TemplateId = template.TemplateId };
            await FillAsync(document, template, storedValues, cancellationToken);
            documents.Add(document);
        }

        db.SubmissionDocuments.AddRange(documents);
        await db.SaveChangesAsync(cancellationToken);
        return documents;
    }

    /// <summary>Ponovo pravi jedan dokument iz sačuvanih vrednosti; <c>null</c> ako ga podnesak nema.</summary>
    public async Task<SubmissionDocumentSummary?> RebuildAsync(
        Guid submissionId, Guid templateId, CancellationToken cancellationToken)
    {
        var document = await db.SubmissionDocuments
            .Include(x => x.Submission)
            .SingleOrDefaultAsync(x => x.SubmissionId == submissionId && x.TemplateId == templateId, cancellationToken);
        if (document is null || document.Submission.Status != SubmissionStatus.Received)
        {
            return null;
        }

        var template = await TemplatesOf(document.Submission.ProcessId, templateId)
            .SingleOrDefaultAsync(cancellationToken);
        if (template is null)
        {
            // Obrazac više nije u procesu: dokument ostaje kakav je bio.
            template = await db.FormTemplates
                .Where(x => x.Id == templateId)
                .Select(x => new TemplateToFill(x.Id, x.Name, x.Mapping, x.OriginalFile, x.Institution.Slug, x.Status))
                .SingleAsync(cancellationToken);
        }

        await FillAsync(document, template, SubmissionSnapshot.ParseArray(document.Submission.Data), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new SubmissionDocumentSummary(document.TemplateId, template.Name, document.Status, document.ErrorCode);
    }

    /// <summary>Potvrđeni obrasci procesa po redosledu; sa <paramref name="templateId"/> samo taj obrazac, i ako je nacrt.</summary>
    private IQueryable<TemplateToFill> TemplatesOf(Guid processId, Guid? templateId = null) =>
        db.ProcessTemplates
            .AsNoTracking()
            .Where(x => x.ProcessId == processId)
            .Where(x => templateId == null
                ? x.Template.Status == TemplateStatus.Confirmed && x.Template.DeletedAt == null
                : x.TemplateId == templateId)
            .OrderBy(x => x.Position)
            .Select(x => new TemplateToFill(
                x.TemplateId, x.Template.Name, x.Template.Mapping, x.Template.OriginalFile, x.Process.Institution.Slug, x.Template.Status));

    private async Task FillAsync(SubmissionDocument document, TemplateToFill template, JsonArray storedValues, CancellationToken cancellationToken)
    {
        var result = await TryFillAsync(template, storedValues, cancellationToken);
        document.Status = result.File is null ? DocumentStatus.Failed : DocumentStatus.Ready;
        document.File = result.File;
        document.ErrorCode = result.ErrorCode;
        if (result.File is null)
        {
            logger.LogWarning(
                "Dokument obrasca {TemplateId} za podnesak {SubmissionId} nije napravljen ({ErrorCode}).",
                template.TemplateId, document.SubmissionId, result.ErrorCode);
        }
    }

    private async Task<PdfFillResult> TryFillAsync(TemplateToFill template, JsonArray storedValues, CancellationToken cancellationToken)
    {
        if (template.Status != TemplateStatus.Confirmed || ParseMapping(template.Mapping) is not { } mapping)
        {
            return PdfFillResult.Failed(AnalyzerFillResult.FillFailed);
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), DocumentTimeZone).DateTime);
        var request = new PdfFillRequest(
            template.OriginalFile, template.Name, mapping, DocumentValues.For(mapping, template.InstitutionSlug, storedValues, today));
        try
        {
            return await filler.FillAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Izuzetak ne sme da obori prijem; poruka ne nosi vrednosti, samo tip greške.
            logger.LogError("Popunjavanje obrasca {TemplateId} je bacilo {Exception}.", template.TemplateId, exception.GetType().Name);
            return PdfFillResult.Failed(AnalyzerFillResult.FillFailed);
        }
    }

    private static JsonObject? ParseMapping(string? mapping)
    {
        try
        {
            return string.IsNullOrEmpty(mapping) ? null : JsonNode.Parse(mapping) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record TemplateToFill(
        Guid TemplateId, string Name, string? Mapping, byte[] OriginalFile, string InstitutionSlug, TemplateStatus Status);
}
