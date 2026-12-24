namespace DailyApi.Currency;

internal interface ICurrencySource
{
    CurrencySourceCredit Credit { get; }

    /// <exception cref="CurrencySourceException">The source is down, too slow, or sent unusable data.</exception>
    Task<RateTable> GetRatesAsync(CancellationToken cancellationToken);
}
