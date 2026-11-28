using TapNi.Api.Infrastructure.Catalog;

namespace TapNi.Api.Features.Catalog;

/// <summary>Javni katalog polja (bez prijave; ne sadrži lične podatke).</summary>
public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/catalog", (FieldCatalog catalog) =>
                TypedResults.Bytes(catalog.Json.ToArray(), "application/json; charset=utf-8"))
            .AllowAnonymous()
            .WithName("GetCatalog")
            .WithTags("Catalog");

        return app;
    }
}
