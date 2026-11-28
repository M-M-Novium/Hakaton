using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TapNi.Api.Infrastructure.Persistence;

namespace TapNi.Api.Infrastructure.Security;

public static class SecurityServiceCollectionExtensions
{
    private const string DeskHubPath = "/hubs/desk";

    public static IServiceCollection AddSecurity(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .Validate(
                o => Encoding.UTF8.GetByteCount(o.SigningKey) >= JwtOptions.MinimumKeyBytes,
                "Jwt__SigningKey mora biti podešen (najmanje 32 bajta).")
            .Validate(o => o.LifetimeMinutes is > 0 and <= 1440, "Jwt__LifetimeMinutes mora biti između 1 i 1440.");

        services.AddSingleton<TokenService>();
        services.AddSingleton<IPasswordHasher<StaffUser>, PasswordHasher<StaffUser>>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer()
            .AddScheme<AuthenticationSchemeOptions, DeskKeyAuthenticationHandler>(DeskKeyAuthentication.Scheme, configureOptions: null);

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = TapNiClaims.Name,
                    RoleClaimType = TapNiClaims.Role,
                };
                bearer.Events = new JwtBearerEvents
                {
                    // Pregledač pri WebSocket rukovanju ne šalje zaglavlje Authorization, pa token stiže kao parametar.
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments(DeskHubPath))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        // Jedna uloga osoblja: radnik sa šalterom (TAPNI_SPEC.md 4.4). Ključ šaltera ovde ne važi, jer politika
        // gleda samo JWT šemu.
        var clerk = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireRole(Roles.Clerk)
            .RequireClaim(TapNiClaims.DeskId)
            .Build();

        services.AddAuthorizationBuilder()
            // Sve što nije izričito javno ili namenjeno terminalu traži prijavljenog radnika.
            .SetFallbackPolicy(clerk)
            .AddPolicy(AuthPolicies.Clerk, clerk)
            .AddPolicy(AuthPolicies.Terminal, policy => policy
                .AddAuthenticationSchemes(DeskKeyAuthentication.Scheme)
                .RequireRole(Roles.Terminal));

        return services;
    }
}
