namespace TapNi.Api.Infrastructure.Persistence;

/// <summary><c>samples/demo-processes.json</c>: demo procesi i njihovi obrasci, redom.</summary>
public sealed record DemoFormsManifest(IReadOnlyList<DemoProcessDefinition> Processes);
