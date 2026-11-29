namespace TapNi.Api.Infrastructure.Persistence;

public sealed class Institution
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Kratka oznaka ustanove (npr. <c>fpn</c>); deo ključeva <c>custom.&lt;ustanova&gt;.&lt;polje&gt;</c>.</summary>
    public required string Slug { get; set; }

    public required string Name { get; set; }

    public List<Desk> Desks { get; set; } = [];
}
