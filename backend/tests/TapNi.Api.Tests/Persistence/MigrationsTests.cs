using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;
using TapNi.Api.Tests.Auth;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Persistence;

/// <summary>
/// Task 4.12: druga migracija dovodi šemu na model iz TAPNI_SPEC.md 5.2 – nad praznom bazom i nad bazom koja je
/// na početnoj migraciji i ima podatke starog modela; seed i dalje radi. Treća (mvp-flow-a grupa 3) dodaje vremena
/// izmene i brisanje obrazaca i procesa bez uklanjanja reda.
/// </summary>
public sealed class MigrationsTests(PostgresServer server)
{
    private static readonly string[] NewTables = ["processes", "process_templates", "submissions", "submission_documents"];
    private static readonly string[] RemovedTables = ["sessions", "form_packages", "form_package_templates"];

    [Fact]
    public async Task Empty_database_gets_all_migrations_and_matches_the_model()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var all = db.Database.GetMigrations().ToList();
        Assert.Equal(3, all.Count);
        Assert.Equal(all, await db.Database.GetAppliedMigrationsAsync(cancellationToken));
        Assert.False(db.Database.HasPendingModelChanges(), "Model i snapshot migracija se razlikuju; treba nova migracija.");
        await AssertTablesAsync(api.Database.ConnectionString, cancellationToken);
    }

    [Fact]
    public async Task Database_on_initial_migration_with_old_data_is_upgraded_and_seed_still_works()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await server.CreateDatabaseAsync(cancellationToken);
        var old = await CreateOldModelDatabaseAsync(database.ConnectionString, cancellationToken);

        await using var factory = new TapNiApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync(cancellationToken));
        await AssertTablesAsync(database.ConnectionString, cancellationToken);

        // Ustanova, šalter i radnik su sačuvani (isti id-jevi); seed ih prepoznaje i ne dodaje nove.
        Assert.Equal(old.InstitutionId, Assert.Single(await db.Institutions.ToListAsync(cancellationToken)).Id);
        Assert.Equal(old.DeskId, Assert.Single(await db.Desks.ToListAsync(cancellationToken)).Id);
        var clerk = Assert.Single(await db.Users.ToListAsync(cancellationToken));
        Assert.Equal(old.ClerkId, clerk.Id);
        Assert.Equal(StaffRole.Clerk, clerk.Role);
        Assert.Equal(old.DeskId, clerk.DeskId);

        // Obrazac prelazi u draft, a ranije sačuvan rezultat analize postaje mapiranje.
        var template = Assert.Single(await db.FormTemplates.ToListAsync(cancellationToken));
        Assert.Equal(TemplateStatus.Draft, template.Status);
        Assert.Contains("\"document_name\"", template.Mapping);

        // Privremeni podnesci starog toka su obrisani; prijava radnika i dalje radi.
        Assert.Empty(await db.Submissions.ToListAsync(cancellationToken));
        using var login = await StaffLoginTests.LoginAsync(client, TapNiApiFactory.ClerkUsername, TapNiApiFactory.ClerkPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task New_constraints_hold_personal_data_rules()
    {
        // Vrednosti postoje samo u stanju received, a PDF samo uz dokument ready (TAPNI_SPEC.md 4.3, 5.2).
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var api = await RunningApi.StartAsync(server, cancellationToken);
        await using var connection = new NpgsqlConnection(api.Database.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var processId = Guid.NewGuid();
        await ExecuteAsync(connection, cancellationToken, """
            INSERT INTO processes (id, institution_id, name) SELECT @p, id, 'Proces' FROM institutions;
            """, ("p", processId));

        var rejectedWithData = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(connection, cancellationToken, """
            INSERT INTO submissions (id, desk_id, process_id, status, data, delete_after)
            SELECT @s, id, @p, 'rejected', '{"personal.first_name":"Marko"}', now() + interval '1 day' FROM desks;
            """, ("s", Guid.NewGuid()), ("p", processId)));
        Assert.Equal("ck_submissions_data_only_received", rejectedWithData.ConstraintName);

        var adminUser = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(connection, cancellationToken, """
            INSERT INTO users (id, institution_id, username, display_name, password_hash, role, desk_id)
            SELECT @u, institution_id, 'admin', 'Admin', 'x', 'admin', id FROM desks;
            """, ("u", Guid.NewGuid())));
        Assert.Equal("ck_users_role", adminUser.ConstraintName);
    }

    private sealed record OldModel(Guid InstitutionId, Guid DeskId, Guid ClerkId);

    /// <summary>Baza na početnoj migraciji sa podacima kakve je pravio stari model (uključujući nalog admin).</summary>
    private static async Task<OldModel> CreateOldModelDatabaseAsync(string connectionString, CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContextOptions.Configure(options, connectionString);
        await using (var db = new AppDbContext(options.Options))
        {
            var initial = db.Database.GetMigrations().First();
            await db.GetService<IMigrator>().MigrateAsync(initial, cancellationToken);
        }

        var old = new OldModel(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var packageId = Guid.NewGuid();
        var templateId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var clerkHash = new PasswordHasher<StaffUser>().HashPassword(
            new StaffUser { Username = TapNiApiFactory.ClerkUsername, DisplayName = string.Empty }, TapNiApiFactory.ClerkPassword);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await ExecuteAsync(connection, cancellationToken, """
            INSERT INTO institutions (id, slug, name) VALUES (@i, 'fpn', 'Fakultet primenjenih nauka – simulacija');
            INSERT INTO desks (id, institution_id, name, desk_key_hash) VALUES (@d, @i, 'Šalter 1', @dk);
            INSERT INTO users (id, institution_id, username, display_name, password_hash, role, desk_id)
                VALUES (@c, @i, 'sluzbenik', 'Službenik', @ch, 'clerk', @d),
                       (@a, @i, 'admin', 'Admin', 'x', 'admin', NULL);
            INSERT INTO form_templates (id, institution_id, name, type, original_file, analysis_result)
                VALUES (@t, @i, 'Zahtev', 'pdf', '\x255044462d'::bytea, '{"document_name":"Zahtev","fields":[]}');
            INSERT INTO form_packages (id, institution_id, service_name) VALUES (@p, @i, 'Upis na master');
            INSERT INTO form_package_templates (package_id, template_id, position) VALUES (@p, @t, 0);
            INSERT INTO sessions (id, desk_id, package_id, status, expires_at) VALUES (@s, @d, @p, 'received', now());
            INSERT INTO submissions (id, session_id, data, delete_after)
                VALUES (@sub, @s, '{"personal.first_name":"Marko"}', now() + interval '1 day');
            """,
            ("i", old.InstitutionId), ("d", old.DeskId), ("dk", DeskKeyHasher.Hash(TapNiApiFactory.DeskKey)),
            ("c", old.ClerkId), ("ch", clerkHash), ("a", Guid.NewGuid()), ("t", templateId), ("p", packageId),
            ("s", sessionId), ("sub", Guid.NewGuid()));

        return old;
    }

    private static async Task AssertTablesAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        foreach (var table in NewTables)
        {
            Assert.True(await TableExistsAsync(connection, table, cancellationToken), $"Nema tabele '{table}'.");
        }

        foreach (var table in RemovedTables)
        {
            Assert.False(await TableExistsAsync(connection, table, cancellationToken), $"Tabela '{table}' je i dalje tu.");
        }
    }

    private static async Task<bool> TableExistsAsync(NpgsqlConnection connection, string table, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT to_regclass(@t) IS NOT NULL", connection);
        command.Parameters.AddWithValue("t", "public." + table);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection, CancellationToken cancellationToken, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
