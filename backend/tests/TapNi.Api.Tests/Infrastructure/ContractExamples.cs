using System.Text.Json;
using System.Text.Json.Nodes;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Primeri iz <c>contracts/examples/</c>, isti koje koriste aplikacija korisnika i terminal.</summary>
public static class ContractExamples
{
    /// <summary>Proces iz <c>process-fields.json</c> i <c>submission.json</c>.</summary>
    public static readonly Guid ProcessId = Guid.Parse("0193f2a4-8a00-7c10-9e00-112233445566");

    public static readonly Guid SubmissionId = Guid.Parse("0193f2a5-2c10-7b4d-8e53-6f7081920314");

    public static readonly JsonSerializerOptions Json = ApiDefaults.ConfigureJson(new JsonSerializerOptions());

    public static string ReadText(string fileName) =>
        File.ReadAllText(Path.Combine(RepositoryPaths.ContractsDirectory, "examples", fileName));

    public static JsonObject Read(string fileName) => JsonNode.Parse(ReadText(fileName))!.AsObject();

    /// <summary>Polja procesa iz <c>process-fields.json</c>.</summary>
    public static List<ProcessField> ProcessFields() =>
        Read("process-fields.json")["fields"].Deserialize<List<ProcessField>>(Json)!;

    /// <summary>Odgovor korisnika iz <c>submission.json</c> (ceo objekat).</summary>
    public static JsonObject Submission() => Read("submission.json");

    /// <summary>Samo <c>values</c> iz <c>submission.json</c>.</summary>
    public static JsonObject SubmissionValues() => Submission()["values"]!.AsObject();
}
