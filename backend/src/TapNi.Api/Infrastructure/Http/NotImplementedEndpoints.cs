using Microsoft.AspNetCore.Http.HttpResults;

namespace TapNi.Api.Infrastructure.Http;

/// <summary>
/// Rute rezervisane za mogućnosti koje još nisu isporučene odgovaraju sa 501 u standardnom obliku greške
/// (ProblemDetails), nikad praznim ili lažno uspešnim odgovorom (spec dev-environment).
/// </summary>
public static class NotImplementedEndpoints
{
    public static RouteHandlerBuilder MapNotImplemented(
        this IEndpointRouteBuilder group, string method, string pattern, string capability, string plannedChange) =>
        group.MapMethods(pattern, [method], () => Problem(capability, plannedChange));

    public static ProblemHttpResult Problem(string capability, string plannedChange) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status501NotImplemented,
            title: "Nije implementirano",
            detail: $"Mogućnost „{capability}“ još nije isporučena; dolazi sa promenom {plannedChange}.",
            extensions: new Dictionary<string, object?> { ["code"] = "not_implemented" });
}
