using System.Text.Json.Nodes;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Processes;

/// <summary>
/// Polja procesa iz potvrđenih mapiranja (design.md mvp-flow-a, odluka 2); potrebna za verifikaciju podnesaka (1.1).
/// </summary>
public sealed class ProcessFieldsTests
{
    private static readonly FieldCatalog Catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);

    [Fact]
    public void Example_mapping_gives_profile_and_manual_fields_without_ignored_ones()
    {
        var fields = ProcessFields.Compute("fpn", [ContractExamples.ReadText("analysis-result.json")], Catalog);

        // f6 (ručni unos bez field_slug), f7 (ignored) i f8 (auto, današnji datum) se ne traže od korisnika.
        Assert.Equal(
            new[] { "personal.first_name", "personal.last_name", "personal.jmbg", "personal.date_of_birth", "custom.fpn.studijski_program" },
            fields.Select(field => field.Key));
        Assert.False(fields.Single(field => field.Key == "personal.date_of_birth").Required);
        var program = fields.Single(field => field.Key == "custom.fpn.studijski_program");
        Assert.Equal("select", program.Type);
        Assert.Equal(3, program.Options!.Count);
    }

    [Fact]
    public void Mapping_built_from_example_fields_gives_back_the_same_fields()
    {
        // Test podaci za podneske (TestData) prave proces iz process-fields.json preko ovakvog mapiranja.
        var expected = ContractExamples.ProcessFields();

        var fields = ProcessFields.Compute("fpn", [TestData.MappingFor(expected)], Catalog);

        Assert.Equal(
            System.Text.Json.JsonSerializer.Serialize(expected, ContractExamples.Json),
            System.Text.Json.JsonSerializer.Serialize(fields, ContractExamples.Json));
    }

    [Fact]
    public void Same_key_in_two_templates_appears_once_with_first_label_and_any_required()
    {
        var first = Mapping("text", ("profile", "personal.jmbg", null, "ЈМБГ", false), ("profile", "personal.first_name", null, "Ime", true));
        var second = Mapping("text", ("profile", "personal.jmbg", null, "JMBG podnosioca", true), ("manual", null, "napomena", "Napomena", false));

        var fields = ProcessFields.Compute("fpn", [first, second], Catalog);

        Assert.Equal(new[] { "personal.jmbg", "personal.first_name", "custom.fpn.napomena" }, fields.Select(field => field.Key));
        Assert.Equal("ЈМБГ", fields[0].Label);
        Assert.True(fields[0].Required);
    }

    [Fact]
    public void Standard_select_key_gets_catalog_options_when_mapping_has_none()
    {
        var fields = ProcessFields.Compute("fpn", [Mapping("select", ("profile", "personal.sex", null, "Pol", true))], Catalog);

        Assert.Equal(new[] { "male", "female" }, Assert.Single(fields).Options!.Select(option => option.Value));
    }

    private static string Mapping(
        string type, params (string Source, string? ProfileKey, string? FieldSlug, string Label, bool Required)[] fields) =>
        new JsonObject
        {
            ["document_type"] = "test",
            ["document_name"] = "Test",
            ["analyzer_version"] = "test",
            ["fields"] = new JsonArray(fields.Select((field, index) => (JsonNode)new JsonObject
            {
                ["id"] = $"f{index}",
                ["label"] = field.Label,
                ["type"] = type,
                ["source"] = field.Source,
                ["profile_key"] = field.ProfileKey,
                ["field_slug"] = field.FieldSlug,
                ["required"] = field.Required,
                ["placement"] = new JsonObject { ["pdf_field_name"] = $"p{index}" },
            }).ToArray()),
        }.ToJsonString();
}
