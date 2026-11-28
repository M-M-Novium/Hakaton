using System.Net;
using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Catalog;

/// <summary>Task 4.3: slice <c>Catalog</c> i pokretanje API-ja sa neispravnim katalogom (spec field-catalog).</summary>
public sealed class CatalogEndpointTests(PostgresServer server)
{
    [Fact]
    public async Task Anonymous_client_gets_whole_catalog_in_source_form()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await server.CreateDatabaseAsync(cancellationToken);
        await using var factory = new TapNiApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/catalog", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken))!;
        var fieldTypes = ReadSource(CatalogLoader.FieldTypesFileName);
        var profileKeys = ReadSource(CatalogLoader.ProfileKeysFileName);

        Assert.Equal(CatalogLoader.SupportedVersion, (int?)body["version"]);
        Assert.True(JsonNode.DeepEquals(fieldTypes["field_types"], body["field_types"]), "field_types se razlikuju od izvora");
        Assert.True(JsonNode.DeepEquals(profileKeys["groups"], body["groups"]), "groups se razlikuju od izvora");
        Assert.True(JsonNode.DeepEquals(profileKeys["profile_keys"], body["profile_keys"]), "profile_keys se razlikuju od izvora");
    }

    [Fact]
    public async Task Api_does_not_start_with_invalid_catalog()
    {
        using var temp = TempCatalog.CopyOfRepositoryCatalog()
            .EditProfileKey("personal.first_name", key => key["type"] = "string");
        var overrides = new Dictionary<string, string?> { ["Catalog:Path"] = temp.Directory };

        // Katalog se proverava pre baze, pa baza ovde ne treba; adresa namerno ne postoji.
        await using var factory = new TapNiApiFactory("Host=127.0.0.1;Port=1;Database=unused", overrides);
        var exception = Record.Exception(() => factory.Services);

        var catalogError = FindInChain<CatalogValidationException>(exception);
        Assert.NotNull(catalogError);
        Assert.Contains("personal.first_name", catalogError.Message);
    }

    private static JsonNode ReadSource(string fileName) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.CatalogDirectory, fileName)))!;

    private static T? FindInChain<T>(Exception? exception)
        where T : Exception
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is T match)
            {
                return match;
            }

            if (current is AggregateException aggregate)
            {
                return aggregate.InnerExceptions.Select(FindInChain<T>).FirstOrDefault(found => found is not null);
            }
        }

        return null;
    }
}
