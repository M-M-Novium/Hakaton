using System.Text.Json.Nodes;
using TapNi.Api.Infrastructure.Catalog;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// Kopija kataloga iz repoa u privremenom folderu, da test može namerno da je pokvari.
/// Brisanjem objekta folder se briše.
/// </summary>
public sealed class TempCatalog : IDisposable
{
    private TempCatalog(string directory) => Directory = directory;

    public string Directory { get; }

    public static TempCatalog CopyOfRepositoryCatalog()
    {
        var directory = Path.Combine(Path.GetTempPath(), "tapni-catalog-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        foreach (var fileName in new[] { CatalogLoader.FieldTypesFileName, CatalogLoader.ProfileKeysFileName })
        {
            File.Copy(Path.Combine(RepositoryPaths.CatalogDirectory, fileName), Path.Combine(directory, fileName));
        }

        return new TempCatalog(directory);
    }

    /// <summary>Menja jedan fajl kataloga kao JSON objekat i upisuje ga nazad.</summary>
    public TempCatalog Edit(string fileName, Action<JsonObject> edit)
    {
        var path = Path.Combine(Directory, fileName);
        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        edit(document);
        File.WriteAllText(path, document.ToJsonString());
        return this;
    }

    /// <summary>Menja stavku iz <c>profile_keys</c> sa zadatim ključem.</summary>
    public TempCatalog EditProfileKey(string key, Action<JsonObject> edit) =>
        Edit(CatalogLoader.ProfileKeysFileName, document => edit(FindProfileKey(document, key)));

    public static JsonObject FindProfileKey(JsonObject profileKeysDocument, string key) =>
        profileKeysDocument["profile_keys"]!.AsArray()
            .Select(item => item!.AsObject())
            .Single(item => (string?)item["key"] == key);

    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // Privremeni folder; ako ga nešto drži otvorenim, ostaje sistemu da ga počisti.
        }
    }
}
