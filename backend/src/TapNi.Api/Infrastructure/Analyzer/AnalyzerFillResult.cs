namespace TapNi.Api.Infrastructure.Analyzer;

/// <summary>Ishod <c>POST /fill</c>: popunjen PDF ili kod greške iz contracts/analyzer-api.md.</summary>
public sealed record AnalyzerFillResult(byte[]? File, string? ErrorCode)
{
    public const string AnalyzerUnavailable = "analyzer_unavailable";
    public const string FillFailed = "fill_failed";

    /// <summary>Kodovi koje analizator sme da vrati i koji se prenose radniku; svaki drugi postaje <see cref="FillFailed"/>.</summary>
    public static readonly IReadOnlySet<string> KnownCodes =
        new HashSet<string>(StringComparer.Ordinal) { "invalid_request", "unreadable_file", "field_missing_in_template", FillFailed };

    public bool Succeeded => File is not null;

    public static AnalyzerFillResult Filled(byte[] file) => new(file, null);

    public static AnalyzerFillResult Failed(string errorCode) => new(null, errorCode);
}
