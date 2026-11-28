namespace TapNi.Api.Tests.Infrastructure;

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
