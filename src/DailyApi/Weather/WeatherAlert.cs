using System.ComponentModel;

namespace DailyApi.Weather;

/// <summary>An official alert, in its issuer's own words.</summary>
internal sealed record WeatherAlert(
    string Id,
    [property: Description("Language the alert is written in. It can differ from the one requested.")] string Language,
    [property: Description("What the alert is about, such as \"Heavy Rainfall\".")] string Event,
    AlertSeverity Severity,
    AlertUrgency Urgency,
    AlertCertainty Certainty,
    string? Headline,
    string? Description,
    [property: Description("What people should do.")] string? Instruction,
    [property: Description("The area concerned, in words.")] string? Area,
    string? Issuer,
    [property: Description("Page with more information.")] Uri? Url,
    DateTimeOffset Sent,
    [property: Description("When the event starts. It can be in the future.")] DateTimeOffset? Onset,
    DateTimeOffset? Expires);
