using Microsoft.AspNetCore.Http.HttpResults;

namespace TapNi.Api.Features.Submissions;

/// <summary>
/// Greške ruta podnesaka (contracts/terminal-api.md, contracts/staff-api.md); klijenti odlučuju po <c>code</c>.
/// Poruke nikad ne sadrže vrednosti polja.
/// </summary>
public static class SubmissionErrors
{
    public static ProblemHttpResult InvalidRequest() =>
        Problem(StatusCodes.Status400BadRequest, "invalid_request", "Podaci nisu čitljivi",
            "Telo zahteva nije JSON u obliku odgovora korisnika (contracts/schemas/submission.schema.json).");

    public static ProblemHttpResult ProcessNotFound() =>
        Problem(StatusCodes.Status404NotFound, "process_not_found", "Proces nije pronađen",
            "Proces ne postoji ili se ne obrađuje na ovom šalteru.");

    public static ProblemHttpResult SubmissionClosed() =>
        Problem(StatusCodes.Status409Conflict, "submission_closed", "Već obrađeno",
            "Podnesak sa ovim identifikatorom je već odštampan ili odbačen.");

    public static ProblemHttpResult InvalidSubmission(Guid submissionId, IReadOnlyList<FieldProblem> fields) =>
        Problem(StatusCodes.Status422UnprocessableEntity, "invalid_submission", "Odgovor nije ispravan",
            "Neka polja nedostaju ili nisu u ispravnom obliku.",
            new Dictionary<string, object?> { ["submission_id"] = submissionId, ["fields"] = fields });

    public static ProblemHttpResult SubmissionNotFound() =>
        Problem(StatusCodes.Status404NotFound, "submission_not_found", "Podnesak nije pronađen",
            "Podnesak ne postoji, pripada drugom šalteru ili je već obrisan.");

    public static ProblemHttpResult NotPrintable() =>
        Problem(StatusCodes.Status409Conflict, "not_printable", "Podnesak se ne štampa",
            "Odbijen podnesak nema dokumente; odbacuje se bez štampe.");

    public static ProblemHttpResult DocumentNotFound() =>
        Problem(StatusCodes.Status404NotFound, "document_not_found", "Dokument nije pronađen",
            "Podnesak nema taj dokument ili je već obrisan.");

    public static ProblemHttpResult DocumentFailed(string? errorCode) =>
        Problem(StatusCodes.Status409Conflict, "document_failed", "Dokument nije napravljen",
            "Dokument nije napravljen; pokreni ponovno pravljenje.",
            new Dictionary<string, object?> { ["error_code"] = errorCode });

    private static ProblemHttpResult Problem(
        int status, string code, string title, string detail, Dictionary<string, object?>? extensions = null)
    {
        extensions ??= [];
        extensions["code"] = code;
        return TypedResults.Problem(statusCode: status, title: title, detail: detail, extensions: extensions);
    }
}
