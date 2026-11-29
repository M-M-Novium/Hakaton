using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Catalog;

/// <summary>Task 4.3: učitavanje i provera kataloga (spec field-catalog).</summary>
public sealed class CatalogLoaderTests
{
    private const string FirstName = "personal.first_name";

    [Fact]
    public void Repository_catalog_is_valid()
    {
        var catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);

        Assert.NotEmpty(catalog.ProfileKeys);
        Assert.NotEmpty(catalog.FieldTypes);
        Assert.All(catalog.ProfileKeys.Values, key => Assert.True(catalog.FieldTypes.ContainsKey(key.Type), key.Key));
    }

    [Fact]
    public void First_name_has_type_labels_and_synonyms()
    {
        var key = CatalogLoader.Load(RepositoryPaths.CatalogDirectory).ProfileKeys[FirstName];

        Assert.Equal("text", key.Type);
        Assert.Equal(new CatalogLabels("Ime", "Име", "First name"), key.Labels);
        foreach (var label in new[] { "Ime", "Име", "First name" })
        {
            Assert.Contains(key.Synonyms, synonym => string.Equals(synonym, label, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData("0101990710006", true)]
    [InlineData("010199071000", false)]
    [InlineData("01019907100061", false)]
    [InlineData("010199071000a", false)]
    public void Jmbg_rule_requires_exactly_13_digits(string value, bool expected)
    {
        var pattern = CatalogLoader.Load(RepositoryPaths.CatalogDirectory).ProfileKeys["personal.jmbg"].Validation?.Pattern;

        Assert.NotNull(pattern);
        Assert.Equal(expected, Regex.IsMatch(value, pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)));
    }

    [Theory]
    [InlineData("date", true)]
    [InlineData("multiselect", true)]
    [InlineData("matrix", false)]
    public void Field_types_state_whether_they_are_in_mvp(string type, bool isMvp)
    {
        var catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);

        Assert.Equal(isMvp, catalog.FieldTypes[type].IsMvp);
    }

    [Fact]
    public void Duplicate_key_is_rejected_and_named()
    {
        using var temp = TempCatalog.CopyOfRepositoryCatalog().Edit(CatalogLoader.ProfileKeysFileName, document =>
        {
            var copy = TempCatalog.FindProfileKey(document, FirstName).DeepClone();
            document["profile_keys"]!.AsArray().Add(copy);
        });

        var error = Assert.Single(LoadErrors(temp));
        Assert.Contains($"'{FirstName}' se ponavlja", error);
    }

    [Fact]
    public void Unknown_type_is_rejected_and_named()
    {
        using var temp = TempCatalog.CopyOfRepositoryCatalog()
            .EditProfileKey(FirstName, key => key["type"] = "string");

        var error = Assert.Single(LoadErrors(temp));
        Assert.Contains($"'{FirstName}'", error);
        Assert.Contains("nepoznat tip 'string'", error);
    }

    [Fact]
    public void Key_without_labels_is_rejected()
    {
        using var temp = TempCatalog.CopyOfRepositoryCatalog()
            .EditProfileKey(FirstName, key => key["labels"]!.AsObject().Remove("cyr"));

        var error = Assert.Single(LoadErrors(temp));
        Assert.Contains($"'{FirstName}' nema sve oznake", error);
    }

    [Fact]
    public void Custom_prefix_is_reserved_and_not_allowed_in_catalog()
    {
        using var temp = TempCatalog.CopyOfRepositoryCatalog()
            .EditProfileKey(FirstName, key => key["key"] = "custom.fpn.ime");

        Assert.Contains(LoadErrors(temp), error => error.Contains("rezervisan", StringComparison.Ordinal));
    }

    [Fact]
    public void All_errors_are_reported_together()
    {
        using var temp = TempCatalog.CopyOfRepositoryCatalog()
            .EditProfileKey(FirstName, key => key["type"] = "string")
            .EditProfileKey("personal.last_name", key => key["synonyms"] = new JsonArray());

        Assert.Equal(2, LoadErrors(temp).Count);
    }

    [Fact]
    public void Missing_file_is_reported()
    {
        using var temp = TempCatalog.CopyOfRepositoryCatalog();
        File.Delete(Path.Combine(temp.Directory, CatalogLoader.FieldTypesFileName));

        Assert.Contains(LoadErrors(temp), error => error.Contains(CatalogLoader.FieldTypesFileName, StringComparison.Ordinal));
    }

    private static IReadOnlyList<string> LoadErrors(TempCatalog temp) =>
        Assert.Throws<CatalogValidationException>(() => CatalogLoader.Load(temp.Directory)).Errors;
}
