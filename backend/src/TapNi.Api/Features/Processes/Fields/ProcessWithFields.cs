namespace TapNi.Api.Features.Processes;

public sealed record ProcessWithFields(Guid Id, string Name, IReadOnlyList<ProcessField> Fields);
