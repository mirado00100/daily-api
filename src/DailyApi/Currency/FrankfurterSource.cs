namespace DailyApi.Currency;

/// <summary>Rates blended from central banks by https://frankfurter.dev. See docs/adr/0002.</summary>
internal sealed partial class FrankfurterSource(IHttpClientFactory clients, ILogger<FrankfurterSource> logger) : ICurrencySource
{
    // Far beyond any real rate, and safe to divide by each other.
    private const decimal SmallestRate = 0.000000000001m;
    private const decimal LargestRate = 1_000_000_000_000m;

    private static readonly Uri RatesUri = new("https://api.frankfurter.dev/v2/rates?base=EUR");

    public CurrencySourceCredit Credit { get; } = new("Frankfurter", new Uri("https://frankfurter.dev"));

    public async Task<RateTable> GetRatesAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = clients.CreateClient(nameof(FrankfurterSource));
            var rows = await client.GetFromJsonAsync<List<Row?>>(RatesUri, cancellationToken) ?? [];
            return new RateTable(ReadRates(rows));
        }
        // Whatever goes wrong with an outside response is the source's failure, except our caller cancelling.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CurrencySourceException("Frankfurter gave no usable rates.", exception);
        }
    }

    /// <summary>Skips unusable rows, so that one bad currency doesn't take the others down.</summary>
    private Dictionary<string, EuroRate> ReadRates(List<Row?> rows)
    {
        var rates = new Dictionary<string, EuroRate>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row is { Quote: { } quote, Rate: >= SmallestRate and <= LargestRate, Date: { } date })
            {
                rates.TryAdd(quote, new EuroRate(row.Rate.Value, date));
            }
        }

        if (rates.Count < rows.Count)
        {
            LogRowsSkipped(rows.Count - rates.Count, rows.Count);
        }

        return rates;
    }

    [LoggerMessage(LogLevel.Warning, "Skipped {Skipped} unusable or repeated rows of {Total} from Frankfurter")]
    private partial void LogRowsSkipped(int skipped, int total);

    private sealed record Row(string? Quote, decimal? Rate, DateOnly? Date);
}
