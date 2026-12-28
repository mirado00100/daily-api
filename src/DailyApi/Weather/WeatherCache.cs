using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

internal sealed class WeatherCache(
    IWeatherSource source,
    SourceQuota quota,
    TimeProvider time,
    IOptions<WeatherOptions> options,
    ILogger<WeatherCache> logger)
    : SourceCache<Coordinates, WeatherForecast>(
        "Weather",
        new CacheRules(options.Value.CacheDuration, options.Value.MaxStaleAge, options.Value.MaxCachedPlaces),
        options.Value,
        quota,
        time,
        logger)
{
    protected override Task<WeatherForecast> FetchAsync(Coordinates key, CancellationToken cancellationToken) =>
        source.GetForecastAsync(key, cancellationToken);
}
