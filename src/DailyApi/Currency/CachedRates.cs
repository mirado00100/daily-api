namespace DailyApi.Currency;

internal sealed record CachedRates(RateTable Table, DateTimeOffset RetrievedAt, bool IsStale);
