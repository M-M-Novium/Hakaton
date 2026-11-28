namespace TapNi.Api.Infrastructure.Realtime;

public static class RealtimeGroups
{
    public static string Desk(Guid deskId) => $"desk:{deskId}";

    public static string Terminal(Guid deskId) => $"terminal:{deskId}";
}
