using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace TapNi.Api.Features.Processes;

public static class ProcessesServiceCollectionExtensions
{
    /// <summary>Ograničenje javne rute polja procesa (design.md mvp-flow-a, rizik „Javna ruta polja procesa bez prijave“).</summary>
    public const string PublicRateLimitPolicy = "public-processes";

    public static IServiceCollection AddProcesses(this IServiceCollection services)
    {
        services.AddOptions<PublicApiOptions>()
            .BindConfiguration(PublicApiOptions.SectionName)
            .Validate(options => options.IsValid(),
                "PublicApi:Url (PUBLIC_API_URL) mora biti adresa oblika http://host:port bez putanje, a ograničenje veće od 0.")
            .ValidateOnStart();

        services.AddRateLimiter(limiter =>
        {
            limiter.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await ProcessErrors.RateLimited().ExecuteAsync(context.HttpContext);
            };
            limiter.AddPolicy(PublicRateLimitPolicy, context =>
            {
                var perMinute = context.RequestServices.GetRequiredService<IOptions<PublicApiOptions>>().Value.ProcessRequestsPerMinute;
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "nepoznata",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = perMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    });
            });
        });

        return services;
    }
}
