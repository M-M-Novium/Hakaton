using System.Text.Json.Nodes;

namespace TapNi.Api.Infrastructure.Analyzer;

/// <summary>Ishod <c>POST /analyze</c>: predlog mapiranja ili kod greške (contracts/staff-api.md, „POST /api/templates“).</summary>
public sealed record AnalyzerAnalysisResult(JsonObject? Mapping, string? ErrorCode)
{
    public const string AnalyzerUnavailable = "analyzer_unavailable";
    public const string UnsupportedFile = "unsupported_file";
    public const string FileTooLarge = "file_too_large";
    public const string UnreadableFile = "unreadable_file";

    /// <summary>Greške fajla koje analizator javlja i koje API prenosi radniku istim kodom.</summary>
    public static readonly IReadOnlySet<string> FileCodes = new HashSet<string>(StringComparer.Ordinal)
    {
        UnsupportedFile, FileTooLarge, UnreadableFile,
    };

    public static AnalyzerAnalysisResult Analyzed(JsonObject mapping) => new(mapping, null);

    public static AnalyzerAnalysisResult Failed(string errorCode) => new(null, errorCode);
}
