namespace TapNi.Api.Infrastructure.Realtime;

// Imena metoda u interfejsima su imena događaja iz contracts/realtime-events.md.
// Događaji nikad ne nose vrednosti polja korisnika.

/// <summary>Događaji koje prima WebApp osoblja na <c>/hubs/desk</c>.</summary>
public interface IDeskClient
{
    Task Ping(PingEvent ping);

    Task TerminalStatusChanged(TerminalStatusChangedEvent status);
}

/// <summary>Događaji koje prima terminal šaltera na <c>/hubs/terminal</c>.</summary>
public interface ITerminalClient
{
    Task Ping(PingEvent ping);
}

public sealed record PingSender(Guid UserId, string Name);

public sealed record PingEvent(Guid PingId, Guid DeskId, DateTimeOffset SentAt, PingSender Sender);

public sealed record TerminalStatusChangedEvent(Guid DeskId, bool Connected, DateTimeOffset ChangedAt);

public static class RealtimeGroups
{
    public static string Desk(Guid deskId) => $"desk:{deskId}";

    public static string Terminal(Guid deskId) => $"terminal:{deskId}";
}
