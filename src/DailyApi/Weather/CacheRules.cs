namespace DailyApi.Weather;

/// <param name="Duration">How long data is reused before asking the source again.</param>
/// <param name="MaxStaleAge">How old data may be and still be returned when the source fails.</param>
/// <param name="MaxItems">How many items to remember.</param>
internal sealed record CacheRules(TimeSpan Duration, TimeSpan MaxStaleAge, int MaxItems);
