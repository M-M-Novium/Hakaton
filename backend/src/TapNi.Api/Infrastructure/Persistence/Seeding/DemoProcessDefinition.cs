namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>
/// Demo proces: naziv i obrasci po redosledu. Obrazac je naziv fajla bez nastavka: <c>&lt;ime&gt;.pdf</c> i
/// <c>&lt;ime&gt;.mapping.json</c> (potvrđeno mapiranje) u istom folderu.
/// </summary>
public sealed record DemoProcessDefinition(string Name, IReadOnlyList<string> Templates);
