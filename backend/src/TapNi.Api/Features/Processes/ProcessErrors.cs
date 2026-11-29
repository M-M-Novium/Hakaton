using Microsoft.AspNetCore.Http.HttpResults;

namespace TapNi.Api.Features.Processes;

/// <summary>Greške ruta procesa (contracts/staff-api.md, „Procesi“; contracts/phone-api.md); klijent odlučuje po <c>code</c>.</summary>
public static class ProcessErrors
{
    public static ProblemHttpResult InvalidRequest() =>
        Problem(StatusCodes.Status400BadRequest, "invalid_request", "Zahtev nije ispravan",
            "Telo mora biti {\"name\": \"…\", \"template_ids\": [\"…\"]}: naziv do 200 znakova i niz različitih UUID-ova.");

    public static ProblemHttpResult ProcessNotFound() =>
        Problem(StatusCodes.Status404NotFound, "process_not_found", "Proces nije pronađen",
            "Proces ne postoji, obrisan je ili pripada drugoj ustanovi.");

    public static ProblemHttpResult ProcessNeedsTemplate() =>
        Problem(StatusCodes.Status422UnprocessableEntity, "process_needs_template", "Proces nema obrazac",
            "Proces mora imati bar jedan obrazac.");

    public static ProblemHttpResult TemplateNotFound(IReadOnlyList<Guid> templateIds) =>
        Problem(StatusCodes.Status404NotFound, "template_not_found", "Obrazac nije pronađen",
            "Neki obrazac ne postoji, obrisan je ili pripada drugoj ustanovi.",
            new Dictionary<string, object?> { ["template_ids"] = templateIds });

    public static ProblemHttpResult TemplateNotConfirmed(IReadOnlyList<Guid> templateIds) =>
        Problem(StatusCodes.Status422UnprocessableEntity, "template_not_confirmed", "Obrazac nije potvrđen",
            "U proces ulaze samo obrasci sa potvrđenim mapiranjem; prvo potvrdi mapiranje.",
            new Dictionary<string, object?> { ["template_ids"] = templateIds });

    public static ProblemHttpResult FieldConflict(IReadOnlyList<string> keys) =>
        Problem(StatusCodes.Status409Conflict, "field_conflict", "Isti ključ sa dva tipa",
            "Izabrani obrasci traže isti podatak u različitim oblicima.",
            new Dictionary<string, object?> { ["keys"] = keys });

    public static ProblemHttpResult ProcessNameTaken() =>
        Problem(StatusCodes.Status409Conflict, "process_name_taken", "Naziv je zauzet",
            "Ustanova već ima proces sa ovim nazivom.");

    public static ProblemHttpResult RateLimited() =>
        Problem(StatusCodes.Status429TooManyRequests, "rate_limited", "Previše zahteva",
            "Previše zahteva sa iste adrese; pokušaj ponovo za minut.");

    private static ProblemHttpResult Problem(
        int status, string code, string title, string detail, Dictionary<string, object?>? extensions = null)
    {
        extensions ??= [];
        extensions["code"] = code;
        return TypedResults.Problem(statusCode: status, title: title, detail: detail, extensions: extensions);
    }
}
