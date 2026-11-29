namespace TapNi.Api.Features.Submissions;

public static class SubmissionsServiceCollectionExtensions
{
    public static IServiceCollection AddSubmissions(this IServiceCollection services)
    {
        services.AddSingleton<SubmissionValidator>();
        services.AddSingleton<SubmissionNotifier>();
        services.AddSingleton<SubmissionCleaner>();
        services.AddScoped<SubmissionDocumentBuilder>();
        services.AddHostedService<SubmissionCleanupService>();
        return services;
    }
}
