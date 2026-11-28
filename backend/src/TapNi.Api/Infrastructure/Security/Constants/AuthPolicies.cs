namespace TapNi.Api.Infrastructure.Security;

public static class AuthPolicies
{
    /// <summary>Službenik ili admin (JWT).</summary>
    public const string Staff = "staff";

    public const string Clerk = "clerk";

    public const string Admin = "admin";

    /// <summary>Terminal šaltera (ključ šaltera).</summary>
    public const string Terminal = "terminal";
}
