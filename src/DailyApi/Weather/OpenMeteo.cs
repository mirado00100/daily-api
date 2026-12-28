namespace DailyApi.Weather;

/// <summary>What Open-Meteo's services have in common.</summary>
internal static class OpenMeteo
{
    public const string Licence = "CC BY 4.0";

    public static readonly Uri LicenceUrl = new("https://creativecommons.org/licenses/by/4.0/");

    public static WeatherSourceCredit CreditFor(string changes) =>
        new("Open-Meteo", new Uri("https://open-meteo.com/"), Licence, LicenceUrl, changes);
}
