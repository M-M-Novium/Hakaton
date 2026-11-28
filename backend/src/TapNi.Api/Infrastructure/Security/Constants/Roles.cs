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
