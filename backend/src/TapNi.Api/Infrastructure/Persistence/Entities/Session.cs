namespace TapNi.Api.Infrastructure.Persistence;

public sealed class Session
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid DeskId { get; set; }

    public Desk Desk { get; set; } = null!;

    public Guid PackageId { get; set; }

    public FormPackage Package { get; set; } = null!;

    public SessionStatus Status { get; set; } = SessionStatus.Waiting;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public byte[]? PublicKey { get; set; }

    /// <summary>Privatni ključ sesije (PKCS#8); briše se posle prijema podneska i pri isteku.</summary>
    public byte[]? PrivateKey { get; set; }

    /// <summary>Heš jednokratnog tokena iz QR koda.</summary>
    public byte[]? TokenHash { get; set; }
}
