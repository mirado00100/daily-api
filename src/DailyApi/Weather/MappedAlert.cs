namespace DailyApi.Weather;

/// <param name="Alert">What callers see.</param>
/// <param name="Shapes">Where the alert applies. Empty when unknown: it then applies everywhere the source covers.</param>
internal sealed record MappedAlert(WeatherAlert Alert, IReadOnlyList<IAlertShape> Shapes)
{
    private static readonly TimeSpan LifeWithoutExpiry = TimeSpan.FromHours(24);

    public bool IsOver(DateTimeOffset now) => (Alert.Expires ?? LatestStart + LifeWithoutExpiry) <= now;

    private DateTimeOffset LatestStart => Alert.Onset is { } onset && onset > Alert.Sent ? onset : Alert.Sent;

    public bool Concerns(Position position) => Shapes.Count == 0 || Shapes.Any(shape => shape.Contains(position));
}
