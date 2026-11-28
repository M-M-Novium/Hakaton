namespace TapNi.Api.Infrastructure.Persistence;

public sealed class FormTemplate
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Name { get; set; }

    public string Type { get; set; } = "pdf";

    public required byte[] OriginalFile { get; set; }

    /// <summary>Rezultat analize u obliku contracts/schemas/analysis-result.schema.json (jsonb).</summary>
    public string? AnalysisResult { get; set; }

    public string? AnalyzerVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
