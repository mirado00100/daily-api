namespace DailyApi.Weather;

internal interface IWeatherSource
{
    WeatherSourceCredit Credit { get; }

    /// <exception cref="WeatherSourceException">The source is down, too slow, or sent unusable data.</exception>
    Task<WeatherForecast> GetForecastAsync(Coordinates coordinates, CancellationToken cancellationToken);
}
