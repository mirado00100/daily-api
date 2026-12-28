using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

internal sealed class PlaceCache(
    IPlaceSource source,
    SourceQuota quota,
    TimeProvider time,
    IOptions<WeatherOptions> options,
    ILogger<PlaceCache> logger)
    : SourceCache<PlaceSearch, IReadOnlyList<Place>>(
        "Place search",
        new CacheRules(options.Value.PlacesCacheDuration, options.Value.PlacesMaxStaleAge, options.Value.MaxCachedSearches),
        options.Value,
        quota,
        time,
        logger)
{
    protected override Task<IReadOnlyList<Place>> FetchAsync(PlaceSearch key, CancellationToken cancellationToken) =>
        source.FindAsync(key, cancellationToken);
}
