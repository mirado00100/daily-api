using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DailyApi.Tests;

/// <summary>Stands in for Open-Meteo. Its default answer is a forecast that starts at the hour <see cref="FakeClock"/> starts at.</summary>
internal sealed class FakeOpenMeteo : HttpMessageHandler
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(3);
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 18, 0, 0, Offset);

    /// <summary>An answer of the place search, in French. Open-Meteo leaves out what it doesn't know.</summary>
    public const string Places = """
        {
          "results": [
            {"id":2988507,"name":"Paris","latitude":48.85341,"longitude":2.3488,"feature_code":"PPLC","country_code":"FR","timezone":"Europe/Paris","country":"France","admin1":"Île-de-France"},
            {"id":4717560,"name":"Paris","latitude":33.66094,"longitude":-95.55551,"feature_code":"PPLA2","country_code":"US","timezone":"America/Chicago","country":"États-Unis","admin1":"Texas"},
            {"id":1880251,"name":"Singapour","latitude":1.28967,"longitude":103.85007,"feature_code":"PPLC","country_code":"SG","timezone":"Asia/Singapore","country":"Singapour"}
          ],
          "generationtime_ms": 0.5
        }
        """;

    private const int HourlyRows = 50;

    private readonly ConcurrentQueue<Uri> _requests = new();

    public IReadOnlyCollection<Uri> Requests => _requests;

    public int Calls => _requests.Count;

    public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } = _ => Json(Forecast());

    /// <summary>A complete answer: the current conditions, 50 hourly rows and 7 days, as Open-Meteo sends them.</summary>
    public static JsonObject Forecast()
    {
        var today = new DateTimeOffset(Now.Date, Offset);
        return new JsonObject
        {
            ["latitude"] = -18.945518,
            ["longitude"] = 47.527092,
            ["utc_offset_seconds"] = (int)Offset.TotalSeconds,
            ["timezone"] = "Indian/Antananarivo",
            ["current"] = new JsonObject
            {
                ["time"] = Now.ToUnixTimeSeconds(),
                ["interval"] = 900,
                ["temperature_2m"] = 27.5,
                ["apparent_temperature"] = 31.6,
                ["relative_humidity_2m"] = 51,
                ["wind_speed_10m"] = 7.8,
                ["wind_direction_10m"] = 81,
                ["weather_code"] = 61,
                ["is_day"] = 1,
            },
            ["hourly"] = new JsonObject
            {
                ["time"] = Values(HourlyRows, i => Now.AddHours(i).ToUnixTimeSeconds()),
                ["temperature_2m"] = Values(HourlyRows, i => 26.5 - i),
                ["weather_code"] = Values(HourlyRows, _ => 3),
                ["precipitation_probability"] = Values(HourlyRows, i => i),
                ["precipitation"] = Values(HourlyRows, _ => 0.4),
                ["wind_speed_10m"] = Values(HourlyRows, _ => 8.7),
                ["wind_direction_10m"] = Values(HourlyRows, _ => 83),
            },
            ["daily"] = new JsonObject
            {
                ["time"] = Values(7, i => today.AddDays(i).ToUnixTimeSeconds()),
                ["weather_code"] = Values(7, _ => 95),
                ["temperature_2m_max"] = Values(7, _ => 28.1),
                ["temperature_2m_min"] = Values(7, _ => 18.7),
                ["precipitation_sum"] = Values(7, _ => 3.1),
                ["precipitation_probability_max"] = Values(7, _ => 88),
                ["sunrise"] = Values(7, i => today.AddDays(i).AddHours(5).ToUnixTimeSeconds()),
                ["sunset"] = Values(7, i => today.AddDays(i).AddHours(18.5).ToUnixTimeSeconds()),
            },
        };
    }

    public static Task<HttpResponseMessage> Json(JsonObject body) => Json(body.ToJsonString());

    public static Task<HttpResponseMessage> Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _requests.Enqueue(request.RequestUri!);
        return Respond(cancellationToken);
    }

    private static JsonNode? Values<T>(int count, Func<int, T> value) =>
        JsonSerializer.SerializeToNode(Enumerable.Range(0, count).Select(value));
}
