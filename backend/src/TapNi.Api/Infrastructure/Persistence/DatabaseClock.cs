namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>Trenutno vreme u preciznosti koju čuva PostgreSQL (mikrosekunde), da odgovor i kasnije čitanje budu isti.</summary>
public static class DatabaseClock
{
    public static DateTimeOffset Now(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return new DateTimeOffset(now.UtcTicks - (now.UtcTicks % 10), TimeSpan.Zero);
    }
}
