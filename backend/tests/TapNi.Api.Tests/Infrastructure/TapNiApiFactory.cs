using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Analyzer;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// Pokreće pravi API (isti <c>Program.cs</c>, uključujući migracije i seed) nad zadatom bazom.
/// Vrednosti ispod su samo za testove i nisu tajne nijednog sistema.
/// </summary>
/// <param name="connectionString">Baza testa (<see cref="PostgresServer.CreateDatabaseAsync"/>).</param>
/// <param name="overrides">Podešavanja koja test menja (npr. <c>Catalog:Path</c>); imaju prednost nad podrazumevanim.</param>
/// <param name="analyzer">
/// Lažni analizator umesto HTTP veze klijenta; bez njega klijent gađa <see cref="UnreachableAnalyzerUrl"/>.
/// </param>
/// <param name="configureServices">Zamena servisa za jedan test (npr. lažni sat ili hvatanje logova).</param>
public sealed class TapNiApiFactory(
    string connectionString,
    IReadOnlyDictionary<string, string?>? overrides = null,
    FakeAnalyzerHandler? analyzer = null,
    Action<IServiceCollection>? configureServices = null)
    : WebApplicationFactory<Program>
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

        // Testovi počinju bez demo obrazaca i procesa; seed demo obrazaca proverava DbSeederTests.
        builder.UseSetting("Seed:DemoForms", "false");
        builder.UseSetting("Seed:DemoFormsPath", RepositoryPaths.SamplesDirectory);

        foreach (var (key, value) in overrides ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        if (analyzer is not null)
        {
            builder.ConfigureTestServices(services =>
                services.AddHttpClient<AnalyzerClient>().ConfigurePrimaryHttpMessageHandler(() => analyzer));
        }

        if (configureServices is not null)
        {
            builder.ConfigureTestServices(configureServices);
        }
    }
}
