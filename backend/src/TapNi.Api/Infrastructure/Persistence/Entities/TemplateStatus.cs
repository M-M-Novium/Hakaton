namespace TapNi.Api.Infrastructure.Persistence;

public enum TemplateStatus
{
    /// <summary>Otpremljen; mapiranje je predlog koji radnik još nije potvrdio.</summary>
    Draft,

    /// <summary>Radnik je potvrdio mapiranje.</summary>
    Confirmed,
}
