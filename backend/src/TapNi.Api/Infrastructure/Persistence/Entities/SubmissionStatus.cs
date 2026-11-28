namespace TapNi.Api.Infrastructure.Persistence;

public enum SubmissionStatus
{
    /// <summary>Verifikacija prošla; vrednosti i dokumenti čekaju radnika.</summary>
    Received,

    /// <summary>Verifikacija nije prošla; postoje samo sporna polja, bez vrednosti.</summary>
    Rejected,

    /// <summary>Odštampan ili odbačen; prazan zapis bez vrednosti i dokumenata do isteka roka.</summary>
    Closed,
}
