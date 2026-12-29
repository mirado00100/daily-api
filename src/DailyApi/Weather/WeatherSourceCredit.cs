using System.ComponentModel;

namespace DailyApi.Weather;

/// <summary>Where the weather comes from, to show next to it.</summary>
internal sealed record WeatherSourceCredit(
    string Name,
    Uri Url,
    string Licence,
    Uri LicenceUrl,
    [property: Description("What this API changed in the source's data.")] string Changes);
