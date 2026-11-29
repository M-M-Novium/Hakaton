namespace TapNi.Api.Features.Submissions;

/// <summary>Razlozi odbijanja polja (contracts/phone-api.md, „Pravila verifikacije“).</summary>
public static class ProblemReasons
{
    public const string NotRequested = "not_requested";
    public const string Required = "required";
    public const string Type = "type";
    public const string Format = "format";
    public const string Option = "option";
}
