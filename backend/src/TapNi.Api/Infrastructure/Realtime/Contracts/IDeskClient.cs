namespace TapNi.Api.Infrastructure.Realtime;

// Imena metoda u interfejsima su imena događaja iz contracts/realtime-events.md.
// Događaji nikad ne nose vrednosti polja korisnika.

/// <summary>Događaji koje prima WebApp osoblja na <c>/hubs/desk</c>.</summary>
public interface IDeskClient
{
    Task Ping(PingEvent ping);

    Task TerminalStatusChanged(TerminalStatusChangedEvent status);
}
