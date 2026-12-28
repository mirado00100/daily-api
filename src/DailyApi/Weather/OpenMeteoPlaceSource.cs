using System.Text.Json.Serialization;

namespace DailyApi.Weather;

/// <summary>Places from GeoNames, searched through https://open-meteo.com. See docs/adr/0005.</summary>
internal sealed class OpenMeteoPlaceSource(IHttpClientFactory clients) : IPlaceSource
{
    private const string SearchUrl = "https://geocoding-api.open-meteo.com/v1/search?count=10&format=json";
    private const string Changes = "Fields renamed, and only some of them kept.";

    public IReadOnlyList<WeatherSourceCredit> Credits { get; } =
    [
        OpenMeteo.CreditFor(Changes),
        new WeatherSourceCredit("GeoNames", new Uri("https://www.geonames.org/"), OpenMeteo.Licence, OpenMeteo.LicenceUrl, Changes),
    ];

    public async Task<IReadOnlyList<Place>> FindAsync(PlaceSearch search, CancellationToken cancellationToken)
    {
        try
        {
            using var client = clients.CreateClient(nameof(OpenMeteoPlaceSource));
            var uri = new Uri($"{SearchUrl}&language={search.Language}&name={Uri.EscapeDataString(search.Name)}");
            return ReadPlaces(await client.GetFromJsonAsync<Answer>(uri, cancellationToken));
        }
        // Whatever goes wrong with an outside response is the source's failure, except our caller cancelling.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new WeatherSourceException("Open-Meteo gave no usable places.", SourceFailures.Classify(exception), exception);
        }
    }

    private static List<Place> ReadPlaces(Answer? answer)
    {
        if (answer is null or { Error: true })
        {
            throw new InvalidDataException("The answer is empty or an error.");
        }

        // Open-Meteo leaves the list out when nothing matches.
        var rows = answer.Results ?? [];
        var places = rows.Select(ReadPlace).OfType<Place>().ToList();
        return rows.Count == 0 || places.Count > 0
            ? places
            : throw new InvalidDataException("None of the places can be used.");
    }

    /// <returns>The place, or <c>null</c> when it can't be shown or used to ask for its weather.</returns>
    private static Place? ReadPlace(Row? row) =>
        row is { Name.Length: > 0, Latitude: >= -90 and <= 90, Longitude: >= -180 and <= 180 }
            ? new Place(row.Name, row.Region, row.Country, row.Latitude.Value, row.Longitude.Value, row.TimeZone)
            : null;

    private sealed record Answer(bool? Error, List<Row?>? Results);

    private sealed record Row(
        string? Name,
        [property: JsonPropertyName("admin1")] string? Region,
        string? Country,
        double? Latitude,
        double? Longitude,
        [property: JsonPropertyName("timezone")] string? TimeZone);
}
