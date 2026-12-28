namespace DailyApi.Weather;

internal interface IPlaceSource
{
    IReadOnlyList<WeatherSourceCredit> Credits { get; }

    /// <returns>The matching places, or an empty list when there are none.</returns>
    /// <exception cref="WeatherSourceException">The source is down, too slow, or sent unusable data.</exception>
    Task<IReadOnlyList<Place>> FindAsync(PlaceSearch search, CancellationToken cancellationToken);
}
