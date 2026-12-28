using System.ComponentModel;

namespace DailyApi.Weather;

internal sealed record Place(
    string Name,
    [property: Description("Largest division of the country, such as a region or state. Null when unknown.")] string? Region,
    [property: Description("Null when unknown.")] string? Country,
    double Latitude,
    double Longitude,
    [property: Description("Time zone of the place, such as Indian/Antananarivo. Null when unknown.")] string? TimeZone);
