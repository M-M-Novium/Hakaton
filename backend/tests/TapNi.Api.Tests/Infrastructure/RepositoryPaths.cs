namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Putanje u repou, nezavisno od toga odakle se testovi pokreću (lokalno ili u kontejneru).</summary>
public static class RepositoryPaths
{
    /// <summary>Postavlja ga slika <c>backend-tests</c> (<c>backend/Dockerfile</c>, faza <c>tests</c>).</summary>
    public const string CatalogVariable = "TAPNI_TEST_CATALOG";

    public static string CatalogDirectory { get; } = FindCatalogDirectory();

    /// <summary><c>contracts/</c> je pored <c>catalog/</c> (i u repou i u slici <c>backend-tests</c>).</summary>
    public static string ContractsDirectory { get; } = FindContractsDirectory();

    /// <summary><c>samples/</c> (demo obrasci) je pored <c>catalog/</c>.</summary>
    public static string SamplesDirectory { get; } =
        Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(CatalogDirectory))!, "samples");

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

    private static string FindContractsDirectory()
    {
        var candidate = Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(CatalogDirectory))!, "contracts");
        return Directory.Exists(candidate)
            ? candidate
            : throw new DirectoryNotFoundException($"Folder contracts/ nije pronađen pored '{CatalogDirectory}'.");
    }
}
