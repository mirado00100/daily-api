namespace DailyApi.Weather;

internal sealed class WeatherSourceException(string message, bool affectsAllPlaces, Exception innerException)
    : Exception(message, innerException)
{
    /// <summary>True when the source itself is down, slow or refusing, and not only its data for one place.</summary>
    public bool AffectsAllPlaces { get; } = affectsAllPlaces;
}
