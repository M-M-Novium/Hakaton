namespace TapNi.Api.Infrastructure.Persistence;

public sealed class Desk
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Name { get; set; }

    /// <summary>SHA-256 heš ključa šaltera; sam ključ se nigde ne čuva.</summary>
    public required byte[] DeskKeyHash { get; set; }
}
