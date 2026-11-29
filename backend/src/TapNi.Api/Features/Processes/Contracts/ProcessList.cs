namespace TapNi.Api.Features.Processes;

public sealed record ProcessList(IReadOnlyList<ProcessSummary> Processes);
