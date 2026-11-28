namespace TapNi.Api.Infrastructure.Persistence;

public sealed class FormPackage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string ServiceName { get; set; }

    /// <summary>Lista <c>profile_key</c> vrednosti koje su obavezne za paket (jsonb niz).</summary>
    public string RequiredFields { get; set; } = "[]";

    public List<FormPackageTemplate> Templates { get; set; } = [];
}
