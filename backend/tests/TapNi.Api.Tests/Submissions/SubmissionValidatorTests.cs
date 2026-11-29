using System.Text.Json;
using System.Text.Json.Nodes;
using TapNi.Api.Features.Processes;
using TapNi.Api.Features.Submissions;
using TapNi.Api.Infrastructure.Catalog;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 1.1: verifikacija odgovora prema poljima procesa (contracts/phone-api.md, „Pravila verifikacije“),
/// nad primerima iz contracts/examples/ (process-fields.json, submission.json).
/// </summary>
public sealed class SubmissionValidatorTests
{
    private static readonly FieldCatalog Catalog = CatalogLoader.Load(RepositoryPaths.CatalogDirectory);
    private static readonly SubmissionValidator Validator = new(Catalog);

    [Fact]
    public void Contract_example_submission_passes_over_example_process_fields()
    {
        var problems = Validator.Validate(ContractExamples.ProcessFields(), ContractExamples.SubmissionValues());

        Assert.Empty(problems);
    }

    [Fact]
    public void Missing_required_field_is_reported_as_required()
    {
        var values = ContractExamples.SubmissionValues();
        values.Remove("contact.email");

        AssertSingleProblem(values, "contact.email", ProblemReasons.Required);
    }

    [Fact]
    public void Missing_optional_field_is_fine()
    {
        var values = ContractExamples.SubmissionValues();
        values.Remove("education.average_grade");
        values.Remove("custom.fpn.nacin_obavestavanja");

        Assert.Empty(Validator.Validate(ContractExamples.ProcessFields(), values));
    }

    [Fact]
    public void Key_the_process_does_not_ask_for_is_not_requested()
    {
        // Spec: proces traži ime i prezime, a odgovor nosi i JMBG.
        List<ProcessField> fields =
        [
            new("personal.first_name", "text", "Ime", true),
            new("personal.last_name", "text", "Prezime", true),
        ];
        var values = new JsonObject
        {
            ["personal.first_name"] = "Đorđe",
            ["personal.last_name"] = "Šćepanović",
            ["personal.jmbg"] = "9999999999999",
        };

        var problem = Assert.Single(Validator.Validate(fields, values));

        Assert.Equal(new FieldProblem("personal.jmbg", ProblemReasons.NotRequested), problem);
    }

    public static TheoryData<string, string> WrongShapes() => new()
    {
        { "personal.first_name", "42" },
        { "personal.date_of_birth", "\"15.05.2002\"" },
        { "personal.date_of_birth", "20020515" },
        { "education.average_grade", "\"8,75\"" },
        { "custom.fpn.saglasnost_obrada", "\"da\"" },
        { "custom.fpn.nacin_obavestavanja", "\"email\"" },
        { "custom.fpn.nacin_obavestavanja", "[\"email\", 1]" },
        { "custom.fpn.nacin_obavestavanja", "[\"email\", \"email\"]" },
        { "custom.fpn.studijski_program", "[\"nauka_o_podacima\"]" },
        { "contact.phone", "null" },
    };

    [Theory]
    [MemberData(nameof(WrongShapes))]
    public void Value_not_in_shape_of_field_type_is_type(string key, string json)
    {
        var values = ContractExamples.SubmissionValues();
        values[key] = JsonNode.Parse(json);

        AssertSingleProblem(values, key, ProblemReasons.Type);
    }

    public static TheoryData<string, string> WrongFormats() => new()
    {
        // JMBG od 12 cifara (spec, scenario „Neispravan format“) i ostala pravila iz kataloga.
        { "personal.jmbg", "\"999999999999\"" },
        { "personal.jmbg", "\"99999999999a9\"" },
        { "personal.first_name", "\"" + new string('a', 51) + "\"" },
        { "contact.email", "\"djordje.example.com\"" },
        { "contact.email", "\"djordje@localhost\"" },
        { "contact.phone", "\"broj\"" },
        { "personal.date_of_birth", "\"2002-02-30\"" },
        { "education.average_grade", "5.5" },
        { "education.average_grade", "10.01" },
    };

    [Theory]
    [MemberData(nameof(WrongFormats))]
    public void Value_breaking_format_rule_is_format(string key, string json)
    {
        var values = ContractExamples.SubmissionValues();
        values[key] = JsonNode.Parse(json);

        AssertSingleProblem(values, key, ProblemReasons.Format);
    }

    [Theory]
    [InlineData("custom.fpn.studijski_program", "\"pravo\"")]
    [InlineData("custom.fpn.nacin_obavestavanja", "[\"email\", \"golub\"]")]
    public void Value_outside_offered_options_is_option(string key, string json)
    {
        var values = ContractExamples.SubmissionValues();
        values[key] = JsonNode.Parse(json);

        AssertSingleProblem(values, key, ProblemReasons.Option);
    }

    [Fact]
    public void Custom_field_uses_rule_from_field_description()
    {
        List<ProcessField> fields =
        [
            new("custom.fpn.broj_dosijea", "text", "Broj dosijea", true,
                Validation: new ProfileKeyValidation("^[0-9]{4}/[0-9]{4}$", null, null, null, null, null)),
        ];

        Assert.Empty(Validator.Validate(fields, new JsonObject { ["custom.fpn.broj_dosijea"] = "2024/0123" }));
        var problem = Assert.Single(Validator.Validate(fields, new JsonObject { ["custom.fpn.broj_dosijea"] = "123" }));
        Assert.Equal(ProblemReasons.Format, problem.Reason);
    }

    [Fact]
    public void Several_problems_come_in_field_order_then_unrequested_keys()
    {
        var values = ContractExamples.SubmissionValues();
        values.Remove("contact.email");
        values["personal.jmbg"] = "123";
        values["document.passport_number"] = "012345678";

        var problems = Validator.Validate(ContractExamples.ProcessFields(), values);

        Assert.Equal(
            new[]
            {
                new FieldProblem("personal.jmbg", ProblemReasons.Format),
                new FieldProblem("contact.email", ProblemReasons.Required),
                new FieldProblem("document.passport_number", ProblemReasons.NotRequested),
            },
            problems);
    }

    [Fact]
    public void Problems_never_carry_values()
    {
        var values = ContractExamples.SubmissionValues();
        values["personal.jmbg"] = "123456789012";
        values["contact.email"] = "tajna-adresa";
        values["custom.fpn.studijski_program"] = "tajni_program";
        values["document.passport_number"] = "PASOS-0042";

        var problems = Validator.Validate(ContractExamples.ProcessFields(), values);
        var serialized = JsonSerializer.Serialize(problems, ContractExamples.Json);

        Assert.Equal(4, problems.Count);
        foreach (var secret in new[] { "123456789012", "tajna-adresa", "tajni_program", "PASOS-0042" })
        {
            Assert.DoesNotContain(secret, serialized, StringComparison.Ordinal);
        }
    }

    private static void AssertSingleProblem(JsonObject values, string key, string reason)
    {
        var problem = Assert.Single(Validator.Validate(ContractExamples.ProcessFields(), values));
        Assert.Equal(new FieldProblem(key, reason), problem);
    }
}
