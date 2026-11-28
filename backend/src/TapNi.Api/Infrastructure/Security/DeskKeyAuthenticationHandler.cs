using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Infrastructure.Security;

/// <summary>
/// Ključ šaltera je slučajan i dug, pa je dovoljan SHA-256 (spor heš nije potreban); u bazi je samo heš.
/// </summary>
public static class DeskKeyHasher
{
    public static byte[] Hash(string deskKey) => SHA256.HashData(Encoding.UTF8.GetBytes(deskKey));
}

/// <summary>
/// Šema <c>DeskKey</c>: terminal se predstavlja ključem svog šaltera u zaglavlju <c>X-Desk-Key</c>, a na
/// <c>/hubs/terminal</c> i parametrom <c>access_token</c>. Identitet nosi šalter i ustanovu, uloga <c>terminal</c>.
/// </summary>
public sealed class DeskKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var deskKey = ReadDeskKey();
        if (string.IsNullOrEmpty(deskKey))
        {
            return AuthenticateResult.NoResult();
        }

        var hash = DeskKeyHasher.Hash(deskKey);
        var desk = await db.Desks
            .AsNoTracking()
            .Where(x => x.DeskKeyHash == hash)
            .Select(x => new { x.Id, x.InstitutionId, x.Name, x.DeskKeyHash })
            .SingleOrDefaultAsync(Context.RequestAborted);

        // Poređenje heševa u konstantnom vremenu (design.md, odluka 4).
        if (desk is null || !CryptographicOperations.FixedTimeEquals(desk.DeskKeyHash, hash))
        {
            return AuthenticateResult.Fail("Nepoznat ključ šaltera.");
        }

        Claim[] claims =
        [
            new(TapNiClaims.Subject, $"terminal:{desk.Id}"),
            new(TapNiClaims.Name, desk.Name),
            new(TapNiClaims.Role, Roles.Terminal),
            new(TapNiClaims.DeskId, desk.Id.ToString()),
            new(TapNiClaims.InstitutionId, desk.InstitutionId.ToString()),
        ];
        var identity = new ClaimsIdentity(claims, Scheme.Name, TapNiClaims.Name, TapNiClaims.Role);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    private string? ReadDeskKey()
    {
        if (Request.Headers.TryGetValue(DeskKeyAuthentication.HeaderName, out var header) && !string.IsNullOrEmpty(header))
        {
            return header.ToString();
        }

        if (Request.Path.StartsWithSegments(DeskKeyAuthentication.TerminalHubPath)
            && Request.Query.TryGetValue(DeskKeyAuthentication.QueryParameter, out var query))
        {
            return query.ToString();
        }

        return null;
    }
}
