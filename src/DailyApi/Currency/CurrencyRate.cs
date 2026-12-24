using System.ComponentModel;

namespace DailyApi.Currency;

internal sealed record CurrencyRate(
    [property: Description("Three-letter code of the currency converted to.")] string Quote,
    [property: Description("What one unit of the base currency is worth, to six significant digits.")] decimal Rate,
    [property: Description("Day the rate was published.")] DateOnly Date);
