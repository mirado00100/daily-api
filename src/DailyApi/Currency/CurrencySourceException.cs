namespace DailyApi.Currency;

internal sealed class CurrencySourceException(string message, Exception innerException)
    : Exception(message, innerException);
