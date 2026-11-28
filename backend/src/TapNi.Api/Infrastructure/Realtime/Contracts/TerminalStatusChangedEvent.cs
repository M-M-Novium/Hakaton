namespace TapNi.Api.Infrastructure.Realtime;

public sealed record TerminalStatusChangedEvent(Guid DeskId, bool Connected, DateTimeOffset ChangedAt);
