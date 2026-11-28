namespace TapNi.Api.Infrastructure.Security;

public static class DeskKeyAuthentication
{
    public const string Scheme = "DeskKey";
    public const string HeaderName = "X-Desk-Key";

    /// <summary>Za SignalR klijente koji pri WebSocket rukovanju ne mogu da pošalju zaglavlje.</summary>
    public const string QueryParameter = "access_token";

    public const string TerminalHubPath = "/hubs/terminal";
}
