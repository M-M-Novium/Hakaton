namespace TapNi.Api.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Nije podešena veza sa bazom: postavi ConnectionStrings__Default (vidi .env.example).");
            }

            AppDbContextOptions.Configure(options, connectionString);
        });

        services.AddOptions<SeedOptions>()
            .BindConfiguration(SeedOptions.SectionName)
            .Validate(o => o.ClerkPassword.Length >= 8, "Seed__ClerkPassword mora biti podešen (najmanje 8 znakova).")
            .Validate(o => o.AdminPassword.Length >= 8, "Seed__AdminPassword mora biti podešen (najmanje 8 znakova).")
            .Validate(o => o.DeskKey.Length >= 32, "Seed__DeskKey mora biti podešen (najmanje 32 znaka).");

        services.AddScoped<DbSeeder>();
        return services;
    }
}
