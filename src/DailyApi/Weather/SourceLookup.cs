namespace DailyApi.Weather;

/// <param name="Found">The data, or <c>null</c> when it can't be retrieved and none recent enough is known.</param>
/// <param name="RetryAfter">How long until the source may be asked again for it.</param>
internal sealed record SourceLookup<T>(CachedData<T>? Found, TimeSpan RetryAfter);

internal sealed record CachedData<T>(T Value, DateTimeOffset RetrievedAt, bool IsStale);
