namespace TapNi.Api.Infrastructure.Persistence;

public sealed class FormPackageTemplate
{
    public Guid PackageId { get; set; }

    public FormPackage Package { get; set; } = null!;

    public Guid TemplateId { get; set; }

    public FormTemplate Template { get; set; } = null!;

    public int Position { get; set; }
}
