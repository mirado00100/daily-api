namespace DailyApi.Weather;

internal sealed class WeatherSourceException(string message, SourceFailure failure, Exception innerException)
    : Exception(message, innerException)
{
    public SourceFailure Failure { get; } = failure;
}
