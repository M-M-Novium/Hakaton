using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "tapni-api";

    public string Audience { get; set; } = "tapni-staff";

    /// <summary>HS256 ključ; dolazi iz okruženja (Jwt__SigningKey), nikad iz repoa.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int LifetimeMinutes { get; set; } = 480;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>Izdaje vremenski ograničen token osoblja: identitet, uloga, ustanova i (za službenika) šalter.</summary>
public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    private readonly JsonWebTokenHandler _handler = new();

    public IssuedToken Issue(StaffUser user)
    {
        var jwt = options.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(jwt.LifetimeMinutes);

        var claims = new Dictionary<string, object>
        {
            [TapNiClaims.Subject] = user.Id.ToString(),
            [TapNiClaims.Name] = user.DisplayName,
            [TapNiClaims.Role] = user.Role.ToRoleName(),
            [TapNiClaims.InstitutionId] = user.InstitutionId.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
        };
        if (user.DeskId is { } deskId)
        {
            claims[TapNiClaims.DeskId] = deskId.ToString();
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        });

        return new IssuedToken(token, expiresAt);
    }
}
