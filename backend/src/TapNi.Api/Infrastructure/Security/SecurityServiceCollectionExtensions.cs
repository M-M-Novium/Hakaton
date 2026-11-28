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

        services.AddAuthorizationBuilder()
            // Sve što nije izričito javno traži prijavu osoblja (TAPNI_SPEC.md 4.4).
            .SetFallbackPolicy(new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .Build())
            .AddPolicy(AuthPolicies.Staff, policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireRole(Roles.Clerk, Roles.Admin))
            .AddPolicy(AuthPolicies.Clerk, policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireRole(Roles.Clerk))
            .AddPolicy(AuthPolicies.Admin, policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireRole(Roles.Admin))
            .AddPolicy(AuthPolicies.Terminal, policy => policy
                .AddAuthenticationSchemes(DeskKeyAuthentication.Scheme)
                .RequireRole(Roles.Terminal));

        return services;
    }
}
