namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Pokreće <see cref="SubmissionCleaner"/> pri pokretanju API-ja i zatim na svakih
/// <c>Submissions:CleanupInterval</c> (podrazumevano 10 minuta), pa podnesak ne ostaje duže od 24h i malo preko toga.
/// </summary>
public sealed class SubmissionCleanupService(
    SubmissionCleaner cleaner, TimeProvider timeProvider, IConfiguration configuration, ILogger<SubmissionCleanupService> logger)
    : BackgroundService
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(10);

    public TimeSpan Interval { get; } = configuration.GetValue("Submissions:CleanupInterval", DefaultInterval);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            try
            {
                await cleaner.DeleteExpiredAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Sledeći krug pokušava ponovo; greška ne gasi servis.
                logger.LogError(exception, "Čišćenje podnesaka nije uspelo.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
