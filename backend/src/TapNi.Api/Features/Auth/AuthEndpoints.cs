using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TapNi.Api.Infrastructure.Persistence;
using TapNi.Api.Infrastructure.Security;

namespace TapNi.Api.Features.Auth;

public sealed record LoginRequest(string? Username, string? Password);

public sealed record InstitutionInfo(Guid Id, string Slug, string Name);

public sealed record DeskInfo(Guid Id, string Name);

public sealed record StaffAccount(Guid Id, string Username, string DisplayName, string Role, InstitutionInfo Institution, DeskInfo? Desk);

public sealed record LoginResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, StaffAccount User);

public sealed record TerminalIdentity(DeskInfo Desk, InstitutionInfo Institution);

/// <summary>Prijava osoblja (JWT) i identitet terminala (ključ šaltera); spec staff-auth.</summary>
public static class AuthEndpoints
{
    private const string InvalidCredentialsMessage = "Pogrešno korisničko ime ili lozinka.";

    // Za nepostojeći nalog se proverava lažni heš, da odgovor traje približno isto kao za postojeći.
    private static readonly StaffUser TimingDummy = new() { Username = string.Empty, DisplayName = string.Empty };
    private static string? s_timingDummyHash;

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");
        auth.MapPost("/login", LoginAsync).AllowAnonymous();
        auth.MapGet("/me", GetCurrentUserAsync).RequireAuthorization(AuthPolicies.Staff);

        app.MapGet("/api/terminal/me", GetTerminalAsync)
            .RequireAuthorization(AuthPolicies.Terminal)
            .WithTags("Terminal");

        return app;
    }

    private static async Task<Results<Ok<LoginResponse>, ValidationProblem, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        AppDbContext db,
        IPasswordHasher<StaffUser> passwordHasher,
        TokenService tokens,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Username))
        {
            errors["username"] = ["Korisničko ime je obavezno."];
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors["password"] = ["Lozinka je obavezna."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors, title: "Prijava nije potpuna");
        }

        var username = StaffUser.NormalizeUsername(request.Username!);
        var user = await db.Users
            .Include(x => x.Institution)
            .Include(x => x.Desk)
            .SingleOrDefaultAsync(x => x.Username == username, cancellationToken);

        if (user is null)
        {
            s_timingDummyHash ??= passwordHasher.HashPassword(TimingDummy, Guid.NewGuid().ToString());
            passwordHasher.VerifyHashedPassword(TimingDummy, s_timingDummyHash, request.Password!);
            return InvalidCredentials();
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password!);
        if (verification == PasswordVerificationResult.Failed)
        {
            return InvalidCredentials();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password!);
            await db.SaveChangesAsync(cancellationToken);
        }

        var token = tokens.Issue(user);
        return TypedResults.Ok(new LoginResponse(token.AccessToken, "Bearer", token.ExpiresAt, ToAccount(user)));
    }

    private static async Task<Results<Ok<StaffAccount>, UnauthorizedHttpResult>> GetCurrentUserAsync(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        var user = await db.Users
            .AsNoTracking()
            .Include(x => x.Institution)
            .Include(x => x.Desk)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);

        return user is null ? TypedResults.Unauthorized() : TypedResults.Ok(ToAccount(user));
    }

    private static async Task<Results<Ok<TerminalIdentity>, UnauthorizedHttpResult>> GetTerminalAsync(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken cancellationToken)
    {
        if (principal.GetDeskId() is not { } deskId)
        {
            return TypedResults.Unauthorized();
        }

        var desk = await db.Desks
            .AsNoTracking()
            .Include(x => x.Institution)
            .SingleOrDefaultAsync(x => x.Id == deskId, cancellationToken);

        return desk is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(new TerminalIdentity(
                new DeskInfo(desk.Id, desk.Name),
                new InstitutionInfo(desk.Institution.Id, desk.Institution.Slug, desk.Institution.Name)));
    }

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "Prijava nije uspela",
            detail: InvalidCredentialsMessage,
            extensions: new Dictionary<string, object?> { ["code"] = "invalid_credentials" });

    private static StaffAccount ToAccount(StaffUser user) =>
        new(
            user.Id,
            user.Username,
            user.DisplayName,
            user.Role.ToRoleName(),
            new InstitutionInfo(user.Institution.Id, user.Institution.Slug, user.Institution.Name),
            user.Desk is null ? null : new DeskInfo(user.Desk.Id, user.Desk.Name));
}
