namespace DailyApi.Weather;

internal sealed record CachedWeather(WeatherForecast Forecast, DateTimeOffset RetrievedAt, bool IsStale);
