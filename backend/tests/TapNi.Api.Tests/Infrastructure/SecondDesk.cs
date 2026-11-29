namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Drugi šalter iz <see cref="TestData.AddSecondDeskAsync"/>; vrednosti su samo za testove.</summary>
public sealed record SecondDesk(Guid DeskId)
{
    public const string Username = "sluzbenik2";
    public const string Password = "Test-Sluzbenik2-2026";
    public const string Key = "tapni-test-salter-2-kljuc-nije-tajna-0123456789abcdef";
}
