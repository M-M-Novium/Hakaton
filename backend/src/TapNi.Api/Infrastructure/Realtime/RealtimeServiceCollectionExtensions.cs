namespace TapNi.Api.Infrastructure.Realtime;

public static class RealtimeServiceCollectionExtensions
{
    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR()
            .AddJsonProtocol(options => ApiDefaults.ConfigureJson(options.PayloadSerializerOptions));
        services.AddSingleton<TerminalConnectionTracker>();
        return services;
    }
}
