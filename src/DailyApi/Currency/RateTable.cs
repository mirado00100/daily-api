using System.Collections.Frozen;
using System.Globalization;

namespace DailyApi.Currency;

/// <summary>What one euro is worth in every known currency. Any other pair is calculated from it.</summary>
internal sealed class RateTable
{
    private const string Euro = "EUR";

    private readonly FrozenDictionary<string, EuroRate> _rates;

    public RateTable(IEnumerable<KeyValuePair<string, EuroRate>> rates)
    {
        var known = new Dictionary<string, EuroRate>(rates, StringComparer.Ordinal);
        if (known.Count == 0 || known.Values.Any(rate => rate.Value <= 0))
        {
            throw new ArgumentException("A rate table needs at least one rate, all above zero.", nameof(rates));
        }

        known[Euro] = new EuroRate(1, known.Values.Max(rate => rate.Date));
        _rates = known.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public bool Contains(string code) => _rates.ContainsKey(code);

    /// <summary>Converts through the euro. The result is as old as the older of its two rates.</summary>
    public CurrencyRate Convert(string from, string to)
    {
        var (fromEuro, toEuro) = (_rates[from], _rates[to]);
        var date = fromEuro.Date < toEuro.Date ? fromEuro.Date : toEuro.Date;
        return new CurrencyRate(to, RoundToSixDigits(toEuro.Value / fromEuro.Value), date);
    }

    /// <summary>The source gives about six significant digits, so more would be false precision.</summary>
    private static decimal RoundToSixDigits(decimal value) =>
        decimal.Parse(value.ToString("G6", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
}
