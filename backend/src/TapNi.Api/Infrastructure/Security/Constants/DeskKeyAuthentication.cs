namespace TapNi.Api.Infrastructure.Security;

public static class DeskKeyAuthentication
{
    public const string Scheme = "DeskKey";
    public const string HeaderName = "X-Desk-Key";

    /// <summary>Jedine rute na kojima ključ šaltera važi (contracts/terminal-api.md).</summary>
    public const string TerminalRoutesPrefix = "/api/terminal";
}
