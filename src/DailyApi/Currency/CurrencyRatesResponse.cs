using System.ComponentModel;

namespace DailyApi.Currency;

internal sealed record CurrencyRatesResponse(
    [property: Description("Three-letter code of the currency converted from.")] string Base,
    IReadOnlyList<CurrencyRate> Rates,
    CurrencySourceCredit Source,
    [property: Description("When this API last got rates from the source.")] DateTimeOffset RetrievedAt,
    [property: Description("True when these are the last known rates, because the source is down or slow.")] bool Stale);
