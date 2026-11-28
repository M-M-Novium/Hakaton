namespace TapNi.Api.Infrastructure.Security;

/// <summary>Tvrdnje u tokenu osoblja i u identitetu terminala (design.md, odluka 4).</summary>
public static class TapNiClaims
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string InstitutionId = "institution_id";
    public const string DeskId = "desk_id";
}
