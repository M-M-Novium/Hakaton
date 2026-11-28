using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Infrastructure;

public static class StartupInitialization
{
    private const int MaxDatabaseAttempts = 15;
    private static readonly TimeSpan DatabaseRetryDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Pre prijema zahteva: proverava katalog i podešavanja, dovodi šemu baze na aktuelnu verziju i obezbeđuje
    /// demo podatke. Svaka greška zaustavlja pokretanje uz poruku šta nije u redu.
    /// </summary>
    public static async Task InitializeTapNiAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("TapNi.Startup");

        var catalog = app.Services.GetRequiredService<FieldCatalog>();
        logger.LogInformation(
            "Katalog polja je učitan: {KeyCount} ključeva, {TypeCount} tipova.",
            catalog.ProfileKeys.Count,
            catalog.FieldTypes.Count);

        _ = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        _ = app.Services.GetRequiredService<IOptions<SeedOptions>>().Value;

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await MigrateAsync(db, logger, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(cancellationToken);
    }

    private static async Task MigrateAsync(AppDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.MigrateAsync(cancellationToken);
                logger.LogInformation("Šema baze je na aktuelnoj verziji.");
                return;
            }
            catch (Exception ex) when (attempt < MaxDatabaseAttempts && IsTransient(ex))
            {
                logger.LogWarning(
                    "Baza još nije dostupna (pokušaj {Attempt}/{MaxAttempts}); sledeći pokušaj za {DelaySeconds} s.",
                    attempt,
                    MaxDatabaseAttempts,
                    DatabaseRetryDelay.TotalSeconds);
                await Task.Delay(DatabaseRetryDelay, cancellationToken);
            }
        }
    }

    private static bool IsTransient(Exception ex) => ex switch
    {
        NpgsqlException { IsTransient: true } => true,
        SocketException => true,
        _ => ex.InnerException is not null && IsTransient(ex.InnerException),
    };
}
