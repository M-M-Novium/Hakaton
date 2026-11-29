namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>Proces podneska: <c>{id, name}</c>.</summary>
public sealed record SubmissionProcess(Guid Id, string Name);
