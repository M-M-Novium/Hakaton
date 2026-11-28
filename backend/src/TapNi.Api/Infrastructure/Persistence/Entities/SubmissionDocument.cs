namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>Popunjen dokument jednog obrasca procesa za jedan podnesak.</summary>
public sealed class SubmissionDocument
{
    public Guid SubmissionId { get; set; }

    public Submission Submission { get; set; } = null!;

    public Guid TemplateId { get; set; }

    public FormTemplate Template { get; set; } = null!;

    public DocumentStatus Status { get; set; }

    /// <summary>Popunjen PDF; postoji samo u stanju <c>ready</c>.</summary>
    public byte[]? File { get; set; }

    /// <summary>Kod greške za <c>failed</c> (npr. <c>field_missing_in_template</c>), bez vrednosti polja.</summary>
    public string? ErrorCode { get; set; }
}
