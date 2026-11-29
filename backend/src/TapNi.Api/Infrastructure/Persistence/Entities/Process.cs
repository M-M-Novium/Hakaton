namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>Usluga ustanove („Upis na master“) sa skupom obrazaca; stalni QR kod procesa nosi njen id.</summary>
public sealed class Process
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Name { get; set; }

    public List<ProcessTemplate> Templates { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// Obrisan proces: QR kod daje <c>404 process_not_found</c>, a podnesci koji čekaju na šalteru ostaju dok se ne
    /// odštampaju ili odbace (contracts/staff-api.md, „DELETE /api/processes/{id}“).
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }
}
