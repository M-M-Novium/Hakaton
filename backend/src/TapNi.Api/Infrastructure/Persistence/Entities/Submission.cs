namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>
/// Odgovor korisnika predat na šalteru (TAPNI_SPEC.md 5.2). Id dodeljuje telefon, pa isti odgovor poslat dvaput
/// daje jedan red. Vrednosti postoje samo u stanju <c>received</c>; u <c>closed</c> ostaje prazan zapis bez ičeg
/// ličnog do <see cref="DeleteAfter"/>.
/// </summary>
public sealed class Submission
{
    /// <summary>Identifikator iz odgovora (<c>submission_id</c>); ne generiše ga server.</summary>
    public Guid Id { get; set; }

    public Guid DeskId { get; set; }

    public Desk Desk { get; set; } = null!;

    public Guid ProcessId { get; set; }

    public Process Process { get; set; } = null!;

    public SubmissionStatus Status { get; set; }

    /// <summary>Potvrđene vrednosti polja (jsonb); brišu se pri štampi, odbacivanju ili posle 24h.</summary>
    public string? Data { get; set; }

    /// <summary>Sporna polja (jsonb niz <c>{key, label, reason}</c>), bez vrednosti; samo za <c>rejected</c>.</summary>
    public string? Problems { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public DateTimeOffset DeleteAfter { get; set; }

    public List<SubmissionDocument> Documents { get; set; } = [];
}
