using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TapNi.Api.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Institution> Institutions => Set<Institution>();

    public DbSet<Desk> Desks => Set<Desk>();

    public DbSet<StaffUser> Users => Set<StaffUser>();

    public DbSet<FormTemplate> FormTemplates => Set<FormTemplate>();

    public DbSet<FormPackage> FormPackages => Set<FormPackage>();

    public DbSet<FormPackageTemplate> FormPackageTemplates => Set<FormPackageTemplate>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<Submission> Submissions => Set<Submission>();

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
