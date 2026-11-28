namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>Obrazac u procesu, sa redosledom (veza više-prema-više).</summary>
public sealed class ProcessTemplate
{
    public Guid ProcessId { get; set; }

    public Process Process { get; set; } = null!;

    public Guid TemplateId { get; set; }

    public FormTemplate Template { get; set; } = null!;

    public int Position { get; set; }
}
