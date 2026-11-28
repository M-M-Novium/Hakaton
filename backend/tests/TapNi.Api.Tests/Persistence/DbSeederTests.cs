using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Persistence;

/// <summary>Task 4.2: migracija i seed pri pokretanju API-ja nad praznom bazom (spec dev-environment).</summary>
public sealed class DbSeederTests(PostgresServer server)
{
    [Fact]
    public async Task Startup_on_empty_database_applies_migrations_and_seeds_demo_data()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await server.CreateDatabaseAsync(cancellationToken);
        await using var factory = new TapNiApiFactory(database.ConnectionString);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync(cancellationToken));

        var snapshot = await SeedSnapshot.ReadAsync(db, cancellationToken);
        Assert.Equal("fpn", snapshot.Institution.Slug);
        Assert.Equal(snapshot.Institution.Id, snapshot.Desk.InstitutionId);

        var user = snapshot.User;
        Assert.Equal(TapNiApiFactory.ClerkUsername, user.Username);
        Assert.Equal(StaffRole.Clerk, user.Role);
        Assert.Equal(snapshot.Institution.Id, user.InstitutionId);
        Assert.Equal(snapshot.Desk.Id, user.DeskId);

        // Tajne se čuvaju samo kao heš.
        Assert.NotEqual(TapNiApiFactory.ClerkPassword, user.PasswordHash);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<StaffUser>>();
        Assert.NotEqual(
            PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(user, user.PasswordHash, TapNiApiFactory.ClerkPassword));
        Assert.Equal(DeskKeyHasher.Hash(TapNiApiFactory.DeskKey), snapshot.Desk.DeskKeyHash);
    }

    [Fact]
    public async Task Second_startup_on_same_database_adds_and_changes_nothing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await server.CreateDatabaseAsync(cancellationToken);

        SeedSnapshot first;
        await using (var factory = new TapNiApiFactory(database.ConnectionString))
        {
            await using var scope = factory.Services.CreateAsyncScope();
            first = await SeedSnapshot.ReadAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), cancellationToken);
        }

        await using (var factory = new TapNiApiFactory(database.ConnectionString))
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var second = await SeedSnapshot.ReadAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), cancellationToken);

            Assert.Equal(first.Institution.Id, second.Institution.Id);
            Assert.Equal(first.Desk.Id, second.Desk.Id);
            Assert.Equal(first.User.Id, second.User.Id);
            Assert.Equal(first.User.PasswordHash, second.User.PasswordHash);
        }
    }

    /// <summary>Stanje seed-a; <see cref="ReadAsync"/> ujedno proverava da postoji tačno po jedan zapis.</summary>
    private sealed record SeedSnapshot(Institution Institution, Desk Desk, StaffUser User)
    {
        public static async Task<SeedSnapshot> ReadAsync(AppDbContext db, CancellationToken cancellationToken) => new(
            Assert.Single(await db.Institutions.AsNoTracking().ToListAsync(cancellationToken)),
            Assert.Single(await db.Desks.AsNoTracking().ToListAsync(cancellationToken)),
            Assert.Single(await db.Users.AsNoTracking().ToListAsync(cancellationToken)));
    }
}
