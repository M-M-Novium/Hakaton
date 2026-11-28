namespace TapNi.Api.Infrastructure.Realtime;

public sealed record PingEvent(Guid PingId, Guid DeskId, DateTimeOffset SentAt, PingSender Sender);
