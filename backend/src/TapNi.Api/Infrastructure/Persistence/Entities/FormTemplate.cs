namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>
/// Prazan AcroForm obrazac ustanove sa mapiranjem polja (TAPNI_SPEC.md 5.2, 7.3). U stanju <c>draft</c> mapiranje
/// je predlog analizatora; tek <c>confirmed</c> mapiranje se koristi za polja procesa i popunjavanje.
/// </summary>
public sealed class FormTemplate
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Name { get; set; }

    /// <summary>Originalni PDF; sadrži samo prazna polja, nikad podatke korisnika.</summary>
    public required byte[] OriginalFile { get; set; }

    public TemplateStatus Status { get; set; } = TemplateStatus.Draft;

    /// <summary>Mapiranje u obliku contracts/schemas/analysis-result.schema.json (jsonb).</summary>
    public string? Mapping { get; set; }

    public string? AnalyzerVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// Obrisan obrazac: nije u listi, ne može u proces i ne otvara se, ali red ostaje dok ga koriste dokumenti
    /// podnesaka koji još čekaju (oni nose naziv obrasca).
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }
}
