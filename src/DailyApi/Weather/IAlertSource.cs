namespace DailyApi.Weather;

internal interface IAlertSource
{
    WeatherSourceCredit Credit { get; }

    /// <summary>Whether the source would announce an alert for this position.</summary>
    bool Covers(Position position);

    /// <returns>Every alert that was not replaced or cancelled, including those that are over.</returns>
    /// <exception cref="WeatherSourceException">The source is down, too slow, or an alert can't be read.</exception>
    Task<IReadOnlyList<MappedAlert>> GetAlertsAsync(CancellationToken cancellationToken);
}
