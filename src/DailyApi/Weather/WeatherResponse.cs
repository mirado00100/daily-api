using System.ComponentModel;

namespace DailyApi.Weather;

internal sealed record WeatherResponse(
    [property: Description("Latitude used, rounded to two decimals.")] double Latitude,
    [property: Description("Longitude used, rounded to two decimals.")] double Longitude,
    [property: Description("Time zone of the place, such as Indian/Antananarivo.")] string TimeZone,
    CurrentWeather Current,
    [property: Description("48 hours, from the hour the weather was retrieved.")] IReadOnlyList<HourlyWeather> Hourly,
    [property: Description("7 days, from the day the weather was retrieved.")] IReadOnlyList<DailyWeather> Daily,
    WeatherSourceCredit Source,
    [property: Description("When this API last got this weather from the source.")] DateTimeOffset RetrievedAt,
    [property: Description("True when this is the last known weather, because the source is down or slow, or its request limit is reached.")] bool Stale);
