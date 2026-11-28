using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Catalog;

/// <summary>Task 4.3: provera ključa uključujući prefiks <c>custom.</c> (spec field-catalog).</summary>
public sealed class FieldCatalogTests
{
    private static readonly FieldCatalog Catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);

    [Theory]
    [InlineData("personal.first_name", ProfileKeyKind.Standard)]
    [InlineData("personal.jmbg", ProfileKeyKind.Standard)]
    [InlineData("custom.fpn.broj_dosijea", ProfileKeyKind.Custom)]
    [InlineData("personal.shoe_size", ProfileKeyKind.Invalid)]
    [InlineData("Personal.First_Name", ProfileKeyKind.Invalid)]
    [InlineData("custom.fpn", ProfileKeyKind.Invalid)]
    [InlineData("custom.FPN.broj", ProfileKeyKind.Invalid)]
    [InlineData("custom.fpn.broj.dosijea", ProfileKeyKind.Invalid)]
    [InlineData("", ProfileKeyKind.Invalid)]
    [InlineData(null, ProfileKeyKind.Invalid)]
    public void Classifies_profile_keys(string? key, ProfileKeyKind expected)
    {
        Assert.Equal(expected, Catalog.Classify(key));
        Assert.Equal(expected != ProfileKeyKind.Invalid, Catalog.IsValidProfileKey(key));
    }
}
