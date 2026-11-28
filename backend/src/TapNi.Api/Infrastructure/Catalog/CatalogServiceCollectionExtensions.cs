using Microsoft.Extensions.Options;

namespace TapNi.Api.Infrastructure.Catalog;

public sealed class CatalogOptions
{
    public const string SectionName = "Catalog";

    /// <summary>Folder sa field-types.json i profile-keys.json; relativna putanja se računa od ContentRoot-a.</summary>
    public string Path { get; set; } = "catalog";
}

public sealed class CatalogValidationException(string directory, IReadOnlyList<string> errors)
    : Exception(
        $"Katalog polja u '{directory}' nije ispravan ({errors.Count}):{Environment.NewLine}"
        + string.Join(Environment.NewLine, errors.Select(error => " - " + error)))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

public static class CatalogServiceCollectionExtensions
{
    public static IServiceCollection AddCatalog(this IServiceCollection services)
    {
        services.AddOptions<CatalogOptions>().BindConfiguration(CatalogOptions.SectionName);
        services.AddSingleton(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<CatalogOptions>>().Value;
            var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
            return CatalogLoader.Load(Path.GetFullPath(options.Path, environment.ContentRootPath));
        });
        return services;
    }
}
