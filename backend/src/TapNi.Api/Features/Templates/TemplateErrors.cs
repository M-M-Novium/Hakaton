using Microsoft.AspNetCore.Http.HttpResults;
using TapNi.Api.Infrastructure.Analyzer;

namespace TapNi.Api.Features.Templates;

/// <summary>Greške ruta obrazaca (contracts/staff-api.md, „Obrasci“); klijent odlučuje po <c>code</c>.</summary>
public static class TemplateErrors
{
    public static ProblemHttpResult InvalidRequest(string detail) =>
        Problem(StatusCodes.Status400BadRequest, "invalid_request", "Zahtev nije ispravan", detail);

    public static ProblemHttpResult TemplateNotFound() =>
        Problem(StatusCodes.Status404NotFound, "template_not_found", "Obrazac nije pronađen",
            "Obrazac ne postoji, obrisan je ili pripada drugoj ustanovi.");

    public static ProblemHttpResult InvalidMapping(IReadOnlyList<MappingError> errors) =>
        Problem(StatusCodes.Status422UnprocessableEntity, "invalid_mapping", "Mapiranje nije ispravno",
            "Neka polja mapiranja ne ispunjavaju pravila potvrđenog mapiranja.",
            new Dictionary<string, object?> { ["errors"] = errors });

    public static ProblemHttpResult TemplateInUse(IReadOnlyList<TemplateProcess> processes, string detail) =>
        Problem(StatusCodes.Status409Conflict, "template_in_use", "Obrazac je u upotrebi", detail,
            new Dictionary<string, object?> { ["processes"] = processes });

    public static ProblemHttpResult FieldConflict(IReadOnlyList<string> keys, IReadOnlyList<TemplateProcess> processes) =>
        Problem(StatusCodes.Status409Conflict, "field_conflict", "Isti ključ sa dva tipa",
            "Posle ove izmene bi se isti ključ u nekom procesu tražio sa dva različita tipa.",
            new Dictionary<string, object?> { ["keys"] = keys, ["processes"] = processes });

    /// <summary>Greška analize: fajl (400/422) ili analizator koji ne radi (503).</summary>
    public static ProblemHttpResult AnalysisFailed(string code) => code switch
    {
        AnalyzerAnalysisResult.UnsupportedFile => UnsupportedFile(),
        AnalyzerAnalysisResult.FileTooLarge => FileTooLarge(),
        AnalyzerAnalysisResult.UnreadableFile => Problem(StatusCodes.Status422UnprocessableEntity, code, "PDF nije čitljiv",
            "PDF je oštećen, zaštićen lozinkom ili u njemu nisu pronađena polja za popunjavanje."),
        _ => Problem(StatusCodes.Status503ServiceUnavailable, AnalyzerAnalysisResult.AnalyzerUnavailable, "Analizator ne radi",
            "Analiza obrazaca trenutno nije dostupna; ništa nije sačuvano. Pokušaj ponovo malo kasnije."),
    };

    public static ProblemHttpResult UnsupportedFile() =>
        Problem(StatusCodes.Status400BadRequest, AnalyzerAnalysisResult.UnsupportedFile, "Fajl nije PDF",
            "Otpremi PDF obrazac sa poljima za popunjavanje.");

    public static ProblemHttpResult FileTooLarge() =>
        Problem(StatusCodes.Status400BadRequest, AnalyzerAnalysisResult.FileTooLarge, "Fajl je prevelik",
            $"Obrazac sme da ima najviše {TemplateLimits.MaxFileBytes / (1024 * 1024)} MB.");

    private static ProblemHttpResult Problem(
        int status, string code, string title, string detail, Dictionary<string, object?>? extensions = null)
    {
        extensions ??= [];
        extensions["code"] = code;
        return TypedResults.Problem(statusCode: status, title: title, detail: detail, extensions: extensions);
    }
}
