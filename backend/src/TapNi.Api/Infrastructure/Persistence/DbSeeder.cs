using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>
/// Demo podaci: izmišljena ustanova, jedan šalter, jedan nalog šalterskog radnika (TAPNI_SPEC.md 4.4: jedna
/// uloga osoblja) i demo obrasci i procesi iz <c>samples/</c> (<see cref="DemoFormsSeeder"/>). Nazivi su podrazumevani, a lozinka i ključ šaltera dolaze isključivo iz okruženja (Seed__*),
/// nikad iz koda.
/// </summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string InstitutionSlug { get; set; } = "fpn";

    public string InstitutionName { get; set; } = "Fakultet primenjenih nauka – simulacija";

    public string DeskName { get; set; } = "Šalter 1";

    public string ClerkUsername { get; set; } = "sluzbenik";

    public string ClerkDisplayName { get; set; } = "Službenik šaltera 1 (simulacija)";

    public string ClerkPassword { get; set; } = string.Empty;

    public string DeskKey { get; set; } = string.Empty;

    /// <summary>Da li se pri pokretanju dodaju demo obrasci i procesi iz <see cref="DemoFormsPath"/>.</summary>
    public bool DemoForms { get; set; } = true;

    /// <summary>Folder sa PDF-ovima, mapiranjima i <c>demo-processes.json</c>, u odnosu na koren aplikacije.</summary>
    public string DemoFormsPath { get; set; } = "samples";
}

/// <summary>Idempotentno: dodaje samo ono što nedostaje i nikad ne menja postojeće zapise.</summary>
public sealed class DbSeeder(
    AppDbContext db,
    IOptions<SeedOptions> options,
    IPasswordHasher<StaffUser> passwordHasher,
    DemoFormsSeeder demoForms,
    ILogger<DbSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var seed = options.Value;

        var institution = await db.Institutions.SingleOrDefaultAsync(x => x.Slug == seed.InstitutionSlug, cancellationToken);
        if (institution is null)
        {
            institution = new Institution { Slug = seed.InstitutionSlug, Name = seed.InstitutionName };
            db.Institutions.Add(institution);
        }

        var desk = await db.Desks.SingleOrDefaultAsync(
            x => x.InstitutionId == institution.Id && x.Name == seed.DeskName, cancellationToken);
        if (desk is null)
        {
            desk = new Desk { Institution = institution, Name = seed.DeskName, DeskKeyHash = DeskKeyHasher.Hash(seed.DeskKey) };
            db.Desks.Add(desk);
        }

        await AddUserIfMissingAsync(seed.ClerkUsername, seed.ClerkDisplayName, StaffRole.Clerk, seed.ClerkPassword, institution, desk, cancellationToken);
        await demoForms.AddMissingAsync(institution, cancellationToken);

        var added = db.ChangeTracker.Entries().Count(entry => entry.State == EntityState.Added);
        await db.SaveChangesAsync(cancellationToken);

        if (added > 0)
        {
            logger.LogInformation("Demo podaci su pripremljeni ({Count} novih zapisa).", added);
        }
        else
        {
            logger.LogInformation("Demo podaci već postoje; ništa nije dodato.");
        }
    }

    private async Task AddUserIfMissingAsync(
        string username,
        string displayName,
        StaffRole role,
        string password,
        Institution institution,
        Desk desk,
        CancellationToken cancellationToken)
    {
        var normalized = StaffUser.NormalizeUsername(username);
        if (await db.Users.AnyAsync(x => x.Username == normalized, cancellationToken))
        {
            return;
        }

        var user = new StaffUser
        {
            Institution = institution,
            Username = normalized,
            DisplayName = displayName,
            Role = role,
            Desk = desk,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        db.Users.Add(user);
    }
}
