namespace TapNi.Api.Features.Templates;

/// <summary>Proces u kom je obrazac (uz <c>409 template_in_use</c> i <c>409 field_conflict</c>).</summary>
public sealed record TemplateProcess(Guid Id, string Name);
