namespace DailyApi.Weather;

/// <summary>What a source knows about the weather of one place.</summary>
internal sealed record WeatherForecast(
    string TimeZone,
    CurrentWeather Current,
    IReadOnlyList<HourlyWeather> Hourly,
    IReadOnlyList<DailyWeather> Daily);
