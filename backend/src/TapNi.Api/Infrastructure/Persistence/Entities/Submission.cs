namespace TapNi.Api.Infrastructure.Persistence;

public sealed class Submission
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid SessionId { get; set; }

    public Session Session { get; set; } = null!;

    /// <summary>Potvrđene vrednosti polja (jsonb); briše se posle štampe, najkasnije posle 24h.</summary>
    public required string Data { get; set; }

    public byte[]? FilledDocument { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public DateTimeOffset DeleteAfter { get; set; }
}
