namespace DailyApi.Weather;

/// <param name="Weather">The weather, or <c>null</c> when it can't be retrieved and none recent enough is known.</param>
/// <param name="RetryAfter">How long until the source may be asked again for this place.</param>
internal sealed record WeatherLookup(CachedWeather? Weather, TimeSpan RetryAfter);
