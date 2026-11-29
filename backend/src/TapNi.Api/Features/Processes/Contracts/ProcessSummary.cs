namespace TapNi.Api.Features.Processes;

/// <summary>Proces u listi (contracts/staff-api.md, „Proces (oblik)“).</summary>
public sealed record ProcessSummary(
    Guid Id,
    string Name,
    IReadOnlyList<ProcessTemplateItem> Templates,
    int FieldCount,
    string QrText,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
