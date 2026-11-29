using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TapNi.Api.Features.Processes;
using TapNi.Api.Infrastructure.Catalog;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Verifikacija odgovora korisnika prema poljima procesa (design.md mvp-flow-a, odluka 3; contracts/phone-api.md,
/// „Pravila verifikacije“). Rezultat nosi samo ključeve i razloge; vrednosti se ne prenose ni u poruke ni u izuzetke.
/// Ista pravila primenjuje aplikacija korisnika pre potvrde.
/// </summary>
public sealed partial class SubmissionValidator(FieldCatalog catalog)
{
    private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(200);
    private static readonly ConcurrentDictionary<string, Regex?> Patterns = new(StringComparer.Ordinal);

    /// <summary>
    /// Vraća sporna polja: prvo polja procesa po njihovom redosledu, zatim netraženi ključevi po redosledu u odgovoru.
    /// Prazna lista znači da je odgovor ispravan. Svako polje ima najviše jedan razlog.
    /// </summary>
    public IReadOnlyList<FieldProblem> Validate(IReadOnlyList<ProcessField> fields, JsonObject values)
    {
        var problems = new List<FieldProblem>();
        var requested = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in fields)
        {
            if (!requested.Add(field.Key))
            {
                continue;
            }

            var reason = values.TryGetPropertyValue(field.Key, out var value)
                ? CheckValue(field, value)
                : field.Required ? ProblemReasons.Required : null;

            if (reason is not null)
            {
                problems.Add(new FieldProblem(field.Key, reason));
            }
        }

        foreach (var (key, _) in values)
        {
            if (!requested.Contains(key))
            {
                problems.Add(new FieldProblem(key, ProblemReasons.NotRequested));
            }
        }

        return problems;
    }

    private string? CheckValue(ProcessField field, JsonNode? value)
    {
        // Prazan tekst i null nisu dozvoljeni: neobavezno polje bez vrednosti se izostavlja (phone-api.md).
        if (value is null || (TryGetString(value, out var empty) && empty.Length == 0))
        {
            return field.Required ? ProblemReasons.Required : ProblemReasons.Type;
        }

        var valueKind = catalog.FieldTypes.TryGetValue(field.Type, out var definition) ? definition.ValueKind : null;
        return valueKind switch
        {
            "string" => TryGetString(value, out var text) ? CheckOptions(field, [text]) ?? CheckText(field, text) : ProblemReasons.Type,
            "date" => CheckDate(value),
            "number" => TryGetNumber(value, out var number) ? CheckNumber(field, number) : ProblemReasons.Type,
            "boolean" => value.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? null : ProblemReasons.Type,
            "string_array" => TryGetStrings(value, out var items) ? CheckOptions(field, items) : ProblemReasons.Type,
            _ => ProblemReasons.Type,
        };
    }

    private static string? CheckOptions(ProcessField field, IReadOnlyList<string> chosen)
    {
        if (field.Options is not { Count: > 0 } options)
        {
            return null;
        }

        return chosen.All(item => options.Any(option => string.Equals(option.Value, item, StringComparison.Ordinal)))
            ? null
            : ProblemReasons.Option;
    }

    private string? CheckText(ProcessField field, string text)
    {
        if (field.Type == "email" && !EmailRegex().IsMatch(text))
        {
            return ProblemReasons.Format;
        }

        if (RulesFor(field) is not { } rules)
        {
            return null;
        }

        if ((rules.MinLength is { } min && text.Length < min) || (rules.MaxLength is { } max && text.Length > max))
        {
            return ProblemReasons.Format;
        }

        if (rules.Pattern is { Length: > 0 } pattern)
        {
            // Pravilo koje ne može da se primeni (neispravan izraz, isteklo vreme) ne propušta vrednost.
            try
            {
                return CompilePattern(pattern)?.IsMatch(text) == true ? null : ProblemReasons.Format;
            }
            catch (RegexMatchTimeoutException)
            {
                return ProblemReasons.Format;
            }
        }

        return null;
    }

    private static string? CheckDate(JsonNode value)
    {
        if (!TryGetString(value, out var text) || !DateShapeRegex().IsMatch(text))
        {
            return ProblemReasons.Type;
        }

        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? null
            : ProblemReasons.Format;
    }

    private string? CheckNumber(ProcessField field, double number)
    {
        if (RulesFor(field) is not { } rules)
        {
            return null;
        }

        return (rules.Min is { } min && number < (double)min) || (rules.Max is { } max && number > (double)max)
            ? ProblemReasons.Format
            : null;
    }

    /// <summary>Standardni ključ: pravilo iz kataloga; prilagođeni ključ: pravilo iz opisa polja.</summary>
    private ProfileKeyValidation? RulesFor(ProcessField field) =>
        catalog.Classify(field.Key) == ProfileKeyKind.Standard
            ? catalog.ProfileKeys[field.Key].Validation
            : field.Validation;

    private static Regex? CompilePattern(string pattern) =>
        Patterns.GetOrAdd(pattern, static source =>
        {
            try
            {
                return new Regex(source, RegexOptions.CultureInvariant, PatternTimeout);
            }
            catch (ArgumentException)
            {
                return null;
            }
        });

    private static bool TryGetString(JsonNode value, out string text)
    {
        if (value is JsonValue jsonValue && value.GetValueKind() == JsonValueKind.String && jsonValue.TryGetValue(out string? result))
        {
            text = result;
            return true;
        }

        text = string.Empty;
        return false;
    }

    private static bool TryGetNumber(JsonNode value, out double number)
    {
        number = 0;
        return value.GetValueKind() == JsonValueKind.Number
            && double.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number)
            && double.IsFinite(number);
    }

    private static bool TryGetStrings(JsonNode value, out IReadOnlyList<string> items)
    {
        var result = new List<string>();
        items = result;
        if (value is not JsonArray array)
        {
            return false;
        }

        foreach (var item in array)
        {
            if (item is null || !TryGetString(item, out var text) || text.Length == 0)
            {
                return false;
            }

            result.Add(text);
        }

        return result.Distinct(StringComparer.Ordinal).Count() == result.Count;
    }

    /// <summary>Adresa ima deo pre <c>@</c> i domen sa bar jednom tačkom (phone-api.md: „sadrži @ i domen“).</summary>
    [GeneratedRegex(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex DateShapeRegex();
}
