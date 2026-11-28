namespace TapNi.Api.Infrastructure.Realtime;

// Imena metoda u interfejsima su imena događaja iz contracts/realtime-events.md.
// Događaji nikad ne nose vrednosti polja korisnika.

/// <summary>Događaji koje prima terminal šaltera na <c>/hubs/terminal</c>.</summary>
public interface ITerminalClient
{
    Task Ping(PingEvent ping);
}
