using System.ComponentModel;

namespace DailyApi.Weather;

internal sealed record PlacesResponse(
    [property: Description("Up to 10 matches, in the source's order. Empty when nothing matches.")] IReadOnlyList<Place> Places,
    IReadOnlyList<WeatherSourceCredit> Sources,
    [property: Description("When this API last got these places from the source.")] DateTimeOffset RetrievedAt,
    [property: Description("True when these are the last known places, because the source is down or slow, or its request limit is reached.")] bool Stale);
