using System.Security.Claims;

namespace TapNi.Api.Infrastructure.Security;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user) => ParseGuid(user.FindFirst(TapNiClaims.Subject)?.Value);

    public static Guid? GetDeskId(this ClaimsPrincipal user) => ParseGuid(user.FindFirst(TapNiClaims.DeskId)?.Value);

    public static Guid? GetInstitutionId(this ClaimsPrincipal user) => ParseGuid(user.FindFirst(TapNiClaims.InstitutionId)?.Value);

    public static string GetDisplayName(this ClaimsPrincipal user) => user.FindFirst(TapNiClaims.Name)?.Value ?? string.Empty;

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;
}
