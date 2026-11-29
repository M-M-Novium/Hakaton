namespace TapNi.Api.Features.Submissions;

public static class SubmissionsServiceCollectionExtensions
{
    public static IServiceCollection AddSubmissions(this IServiceCollection services)
    {
        services.AddSingleton<SubmissionValidator>();
        return services;
    }
}
