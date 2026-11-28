using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// Pokreće pravi API (isti <c>Program.cs</c>, uključujući migracije i seed) nad zadatom bazom.
/// Vrednosti ispod su samo za testove i nisu tajne nijednog sistema.
/// </summary>
public sealed class TapNiApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string JwtSigningKey = "tapni-test-jwt-kljuc-nije-tajna-0123456789abcdef";
    public const string ClerkUsername = "sluzbenik";
    public const string ClerkPassword = "Test-Sluzbenik-2026";
    public const string DeskKey = "tapni-test-salter-kljuc-nije-tajna-0123456789abcdef";

    /// <summary>Adresa na kojoj sigurno ništa ne sluša: testovi nikad ne zavise od pokrenutog analizatora.</summary>
    public const string UnreachableAnalyzerUrl = "http://127.0.0.1:1";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Okruženje „Testing“ ne učitava appsettings.Development.json, pa se sve što testu treba zadaje ovde.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Catalog:Path", RepositoryPaths.CatalogDirectory);
        builder.UseSetting("Jwt:SigningKey", JwtSigningKey);
        builder.UseSetting("Seed:ClerkUsername", ClerkUsername);
        builder.UseSetting("Seed:ClerkPassword", ClerkPassword);
        builder.UseSetting("Seed:DeskKey", DeskKey);
        builder.UseSetting("Analyzer:BaseUrl", UnreachableAnalyzerUrl);
    }
}

/// <summary>Putanje u repou, nezavisno od toga odakle se testovi pokreću (lokalno ili u kontejneru).</summary>
public static class RepositoryPaths
{
    /// <summary>Postavlja ga slika <c>backend-tests</c> (<c>backend/Dockerfile</c>, faza <c>tests</c>).</summary>
    public const string CatalogVariable = "TAPNI_TEST_CATALOG";

    public static string CatalogDirectory { get; } = FindCatalogDirectory();

    private static string FindCatalogDirectory()
    {
        if (Environment.GetEnvironmentVariable(CatalogVariable) is { Length: > 0 } configured)
        {
            return configured;
        }

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "catalog");
            if (File.Exists(Path.Combine(candidate, "profile-keys.json")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            $"Folder catalog/ nije pronađen iznad '{AppContext.BaseDirectory}'; testovi se pokreću iz repoa.");
    }
}
