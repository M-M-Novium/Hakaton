using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Ručno sastavljeni JWT tokeni osoblja, za slučajeve koje prava prijava ne može da napravi (npr. istekao token).</summary>
public static class TestTokens
{
    // Iste vrednosti kao appsettings.json (Jwt:Issuer, Jwt:Audience).
    public const string Issuer = "tapni-api";
    public const string Audience = "tapni-staff";

    public static string Create(
        IDictionary<string, object> claims, DateTime issuedAt, DateTime expires, string signingKey = TapNiApiFactory.JwtSigningKey) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Claims = claims,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
        });
}
