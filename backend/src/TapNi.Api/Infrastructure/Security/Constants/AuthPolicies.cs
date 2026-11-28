namespace TapNi.Api.Infrastructure.Security;

public static class AuthPolicies
{
    /// <summary>
    /// Prijavljen šalterski radnik (JWT sa ulogom <c>clerk</c>) vezan za šalter. Važi i kao podrazumevana politika
    /// za svaku rutu koja ne navodi pristup.
    /// </summary>
    public const string Clerk = "clerk";

    /// <summary>Terminal šaltera (ključ šaltera).</summary>
    public const string Terminal = "terminal";
}
