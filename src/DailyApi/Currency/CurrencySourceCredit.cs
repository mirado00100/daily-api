namespace DailyApi.Currency;

/// <summary>Where the rates come from, to show next to them.</summary>
internal sealed record CurrencySourceCredit(string Name, Uri Url);
