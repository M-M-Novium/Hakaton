namespace TapNi.Api.Infrastructure.Realtime;

// Imena metoda u interfejsima su imena događaja iz contracts/realtime-events.md.
// Događaji nikad ne nose vrednosti polja korisnika.

/// <summary>Događaji koje prima WebApp osoblja na <c>/hubs/desk</c>.</summary>
public interface IDeskClient
{
    Task Ping(PingEvent ping);

    /// <summary>Terminal šaltera je predao odgovor, a server ga je prihvatio ili odbio.</summary>
    Task SubmissionReceived(SubmissionSummary submission);

    /// <summary>Podnesak šaltera je odštampan, odbačen ili obrisan posle 24h.</summary>
    Task SubmissionRemoved(SubmissionRemovedEvent removed);
}
