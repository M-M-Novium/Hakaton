namespace TapNi.Api.Features.Submissions;

/// <summary>Podnesak se briše najkasnije 24 sata posle prijema (TAPNI_SPEC.md 4.3, 8).</summary>
public static class SubmissionRetention
{
    public static readonly TimeSpan Period = TimeSpan.FromHours(24);
}
