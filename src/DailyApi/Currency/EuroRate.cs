namespace DailyApi.Currency;

/// <summary>What one euro was worth in a currency, on a date.</summary>
internal readonly record struct EuroRate(decimal Value, DateOnly Date);
