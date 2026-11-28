using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>
/// Baza API-ja. Entiteti (folder <c>Entities/</c>) su iz TAPNI_SPEC.md 5.2, a njihova mapiranja u
/// <c>Configurations/</c>. Šemu prave migracije: početna (stari model) i druga (model 2.0, task 4.12); svaka
/// sledeća izmena oblika ide novom migracijom. Na serveru NE postoje profili građana.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Institution> Institutions => Set<Institution>();

    public DbSet<Desk> Desks => Set<Desk>();

    public DbSet<StaffUser> Users => Set<StaffUser>();

    public DbSet<FormTemplate> FormTemplates => Set<FormTemplate>();

    public DbSet<Process> Processes => Set<Process>();

    public DbSet<ProcessTemplate> ProcessTemplates => Set<ProcessTemplate>();

    public DbSet<Submission> Submissions => Set<Submission>();

    public DbSet<SubmissionDocument> SubmissionDocuments => Set<SubmissionDocument>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}

public static class AppDbContextOptions
{
    /// <summary>Isto podešavanje za rad API-ja i za alat <c>dotnet ef</c>: Npgsql + imena u snake_case obliku.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
}

/// <summary>Za <c>dotnet ef migrations add</c>: pravi kontekst bez pokretanja API-ja (bez tajni i bez baze).</summary>
public sealed class DesignTimeAppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default") is { Length: > 0 } configured
            ? configured
            : "Host=localhost;Database=tapni_design_time;Username=tapni;Password=design-time";
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContextOptions.Configure(builder, connectionString);
        return new AppDbContext(builder.Options);
    }
}
