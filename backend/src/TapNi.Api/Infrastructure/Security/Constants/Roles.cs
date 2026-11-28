using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Infrastructure.Security;

public static class Roles
{
    /// <summary>Šalterski radnik – jedina uloga osoblja.</summary>
    public const string Clerk = "clerk";

    /// <summary>Terminal šaltera; dodeljuje je šema <c>DeskKey</c>, nikad token osoblja.</summary>
    public const string Terminal = "terminal";

    public static string ToRoleName(this StaffRole role) => role switch
    {
        StaffRole.Clerk => Clerk,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Nepoznata uloga."),
    };
}
