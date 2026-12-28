using System.ComponentModel;

namespace DailyApi.Weather;

internal sealed record AlertsResponse(
    double Latitude,
    double Longitude,
    [property: Description("False when no source announces alerts for this position. That doesn't mean there is no danger.")] bool Covered,
    [property: Description("Alerts in force or announced for later. Empty when there are none. Null when the position is not covered.")] IReadOnlyList<WeatherAlert>? Alerts,
    [property: Description("Null when the position is not covered.")] WeatherSourceCredit? Source,
    [property: Description("When this API last got the alerts from the source. Null when the position is not covered.")] DateTimeOffset? RetrievedAt,
    [property: Description("True when these are the last known alerts, because the source is down or slow. A newer alert may be missing.")] bool Stale);
