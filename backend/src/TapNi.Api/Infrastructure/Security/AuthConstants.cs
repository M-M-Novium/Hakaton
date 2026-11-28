using System.Security.Claims;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Infrastructure.Security;

public static class Roles
{
    public const string Clerk = "clerk";
    public const string Admin = "admin";
    public const string Terminal = "terminal";

    public static string ToRoleName(this StaffRole role) => role switch
    {
        StaffRole.Clerk => Clerk,
        StaffRole.Admin => Admin,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Nepoznata uloga."),
    };
}

/// <summary>Tvrdnje u tokenu osoblja i u identitetu terminala (design.md, odluka 4).</summary>
public static class TapNiClaims
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string InstitutionId = "institution_id";
    public const string DeskId = "desk_id";
}

public static class AuthPolicies
{
    /// <summary>Službenik ili admin (JWT).</summary>
    public const string Staff = "staff";

    public const string Clerk = "clerk";

    public const string Admin = "admin";

    /// <summary>Terminal šaltera (ključ šaltera).</summary>
    public const string Terminal = "terminal";
}

public static class DeskKeyAuthentication
{
    public const string Scheme = "DeskKey";
    public const string HeaderName = "X-Desk-Key";

    /// <summary>Za SignalR klijente koji pri WebSocket rukovanju ne mogu da pošalju zaglavlje.</summary>
    public const string QueryParameter = "access_token";

    public const string TerminalHubPath = "/hubs/terminal";
}

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user) => ParseGuid(user.FindFirst(TapNiClaims.Subject)?.Value);

    public static Guid? GetDeskId(this ClaimsPrincipal user) => ParseGuid(user.FindFirst(TapNiClaims.DeskId)?.Value);

    public static Guid? GetInstitutionId(this ClaimsPrincipal user) => ParseGuid(user.FindFirst(TapNiClaims.InstitutionId)?.Value);

    public static string GetDisplayName(this ClaimsPrincipal user) => user.FindFirst(TapNiClaims.Name)?.Value ?? string.Empty;

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;
}
