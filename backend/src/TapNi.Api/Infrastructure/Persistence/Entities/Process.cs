namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>Usluga ustanove („Upis na master“) sa skupom obrazaca; stalni QR kod procesa nosi njen id.</summary>
public sealed class Process
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Name { get; set; }

    public List<ProcessTemplate> Templates { get; set; } = [];
}
