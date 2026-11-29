namespace TapNi.Api.Infrastructure.Realtime;

/// <summary>Zašto je podnesak nestao sa liste šaltera; u JSON-u <c>printed</c>, <c>dismissed</c>, <c>expired</c>.</summary>
public enum SubmissionRemovalReason
{
    Printed,
    Dismissed,
    Expired,
}
