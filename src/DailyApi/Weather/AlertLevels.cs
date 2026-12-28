using System.Text.Json.Serialization;

namespace DailyApi.Weather;

/// <summary>The most severe first: alerts are sorted in this order.</summary>
[JsonConverter(typeof(KebabCaseEnumConverter<AlertSeverity>))]
internal enum AlertSeverity
{
    Extreme,
    Severe,
    Moderate,
    Minor,
    Unknown,
}

[JsonConverter(typeof(KebabCaseEnumConverter<AlertUrgency>))]
internal enum AlertUrgency
{
    Immediate,
    Expected,
    Future,
    Past,
    Unknown,
}

[JsonConverter(typeof(KebabCaseEnumConverter<AlertCertainty>))]
internal enum AlertCertainty
{
    Observed,
    Likely,
    Possible,
    Unlikely,
    Unknown,
}
