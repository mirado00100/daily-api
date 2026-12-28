using System.Net;
using System.Text.Json;
using System.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace DailyApi.Tests.Weather;

public sealed class PlacesTests
{
    private const string Route = "/v1/weather/places";
    private const string Paris = $"{Route}?name=Paris";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Criterion 1: the matching places and their sources.

    [Fact]
    public async Task GetPlaces_ReturnsEachMatchInTheSourceOrder()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Paris);

        var places = body.GetProperty("places").EnumerateArray().ToList();
        Assert.Equal(["France", "États-Unis", "Singapour"], places.Select(p => p.GetProperty("country").GetString()));
        Assert.Equal("Paris", places[0].GetProperty("name").GetString());
        Assert.Equal("Île-de-France", places[0].GetProperty("region").GetString());
        Assert.Equal(48.85341, places[0].GetProperty("latitude").GetDouble());
        Assert.Equal(2.3488, places[0].GetProperty("longitude").GetDouble());
        Assert.Equal("Europe/Paris", places[0].GetProperty("timeZone").GetString());
        Assert.Equal(api.Clock.GetUtcNow(), body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.False(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task GetPlaces_WhenTheRegionIsUnknown_ReturnsNullForIt()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Paris);

        Assert.Equal(JsonValueKind.Null, body.GetProperty("places")[2].GetProperty("region").ValueKind);
    }

    [Fact]
    public async Task GetPlaces_CreditsOpenMeteoAndGeoNames()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Paris);

        var sources = body.GetProperty("sources").EnumerateArray().ToList();
        Assert.Equal(["Open-Meteo", "GeoNames"], sources.Select(s => s.GetProperty("name").GetString()));
        Assert.Equal(["https://open-meteo.com/", "https://www.geonames.org/"], sources.Select(s => s.GetProperty("url").GetString()));
        Assert.All(sources, source =>
        {
            Assert.Equal("CC BY 4.0", source.GetProperty("licence").GetString());
            Assert.Equal("https://creativecommons.org/licenses/by/4.0/", source.GetProperty("licenceUrl").GetString());
            Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("changes").GetString()));
        });
    }

    [Fact]
    public async Task GetPlaces_WhenNothingMatches_ReturnsAnEmptyList()
    {
        await using var api = new ApiFactory();
        api.OpenMeteoPlaces.Respond = _ => FakeOpenMeteo.Json("""{"generationtime_ms":0.4}""");

        var body = await GetOkAsync(api, $"{Route}?name=Zzzzqqq");

        Assert.Empty(body.GetProperty("places").EnumerateArray());
        Assert.False(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task GetPlaces_WhenSomeMatchesAreUnusable_KeepsTheOthers()
    {
        await using var api = new ApiFactory();
        api.OpenMeteoPlaces.Respond = _ => FakeOpenMeteo.Json("""
            {"results":[null, {}, {"name":"No position"}, {"name":"Off the map","latitude":91,"longitude":0},
             {"latitude":1,"longitude":1}, {"name":"Paris","latitude":48.85341,"longitude":2.3488}]}
            """);

        var body = await GetOkAsync(api, Paris);

        var place = Assert.Single(body.GetProperty("places").EnumerateArray());
        Assert.Equal("Paris", place.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, place.GetProperty("country").ValueKind);
        Assert.Equal(JsonValueKind.Null, place.GetProperty("timeZone").ValueKind);
    }

    [Fact]
    public async Task Documentation_StatesWhatTheSourcesRequireOfConsumers()
    {
        await using var api = new ApiFactory();

        var document = await GetOkAsync(api, "/openapi/v1.json");

        var description = document.GetProperty("paths").GetProperty(Route).GetProperty("get").GetProperty("description").GetString();
        Assert.Contains("non-commercial", description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("https://open-meteo.com/", description, StringComparison.Ordinal);
        Assert.Contains("https://www.geonames.org/", description, StringComparison.Ordinal);
        Assert.Contains("https://creativecommons.org/licenses/by/4.0/", description, StringComparison.Ordinal);
        Assert.Contains("Retry-After", description, StringComparison.Ordinal);
    }

    // Criterion 2: the name and the language.

    [Theory]
    [InlineData("name=Paris", "Paris", "fr")]
    [InlineData("name=%20Paris%20&language=en", "Paris", "en")]
    [InlineData("name=Paris&language=EN", "Paris", "en")]
    [InlineData("name=Paris&language=", "Paris", "fr")]
    [InlineData("name=To", "To", "fr")]
    [InlineData("name=Saint%20%20%09Denis", "Saint Denis", "fr")]
    [InlineData("name=Nosy%20Be%20%26%20count=99", "Nosy Be & count=99", "fr")]
    [InlineData("name=%E6%9D%B1%E4%BA%AC", "東京", "fr")]
    public async Task GetPlaces_AsksTheSourceForTenMatchesInTheLanguage(string query, string name, string language)
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, $"{Route}?{query}");

        var uri = Assert.Single(api.OpenMeteoPlaces.Requests);
        Assert.Equal("https://geocoding-api.open-meteo.com/v1/search", uri.GetLeftPart(UriPartial.Path));
        var sent = HttpUtility.ParseQueryString(uri.Query);
        Assert.Equal(name, sent["name"]);
        Assert.Equal("10", sent["count"]);
        Assert.Equal(language, sent["language"]);
    }

    [Theory]
    [InlineData("", "name")]
    [InlineData("name=", "name")]
    [InlineData("name=a", "name")]
    [InlineData("name=%20a%20", "name")]
    [InlineData("name=Paris&language=de", "language")]
    public async Task GetPlaces_WithBadInput_Returns400NamingTheParameter(string query, string parameter)
    {
        await using var api = new ApiFactory();

        await AssertBadRequestAsync(api, $"{Route}?{query}", parameter);
    }

    [Fact]
    public async Task GetPlaces_WithANameOver100Characters_Returns400()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, $"{Route}?name={new string('a', 100)}");
        api.Clock.Advance(TimeSpan.FromMinutes(1));

        await AssertBadRequestAsync(api, $"{Route}?name={new string('a', 101)}", "name", sourceCalls: 1);
    }

    // Criterion 3: cache.

    [Fact]
    public async Task GetPlaces_ForTheSameNameWithinADay_CallsTheSourceOnce()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromHours(23));
        await GetOkAsync(api, $"{Route}?name=%20PARIS&language=fr");

        Assert.Equal(1, api.OpenMeteoPlaces.Calls);
    }

    [Fact]
    public async Task GetPlaces_AfterADay_CallsTheSourceAgain()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromDays(1));
        var body = await GetOkAsync(api, Paris);

        Assert.Equal(2, api.OpenMeteoPlaces.Calls);
        Assert.False(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task GetPlaces_InAnotherLanguage_CallsTheSourceForIt()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Paris);
        await GetOkAsync(api, $"{Paris}&language=en");

        Assert.Equal(2, api.OpenMeteoPlaces.Calls);
    }

    [Fact]
    public async Task GetPlaces_WhenNothingMatched_RemembersIt()
    {
        await using var api = new ApiFactory();
        api.OpenMeteoPlaces.Respond = _ => FakeOpenMeteo.Json("{}");

        await GetOkAsync(api, Paris);
        await GetOkAsync(api, Paris);

        Assert.Equal(1, api.OpenMeteoPlaces.Calls);
    }

    [Fact]
    public async Task GetPlaces_WhenTheCacheIsFull_DropsTheLeastRecentlyUsedSearch()
    {
        await using var api = new ApiFactory(("Weather:MaxCachedSearches", "2"));
        await GetOkAsync(api, Paris);
        await GetOkAsync(api, $"{Route}?name=Lima");
        await GetOkAsync(api, Paris);
        await GetOkAsync(api, $"{Route}?name=Tokyo");
        Assert.Equal(3, api.OpenMeteoPlaces.Calls);

        await GetOkAsync(api, Paris);
        Assert.Equal(3, api.OpenMeteoPlaces.Calls);

        await GetOkAsync(api, $"{Route}?name=Lima");
        Assert.Equal(4, api.OpenMeteoPlaces.Calls);
    }

    // Criterion 4: the source is down, slow or sends nonsense.

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetPlaces_WhenSourceFailsWithoutKnownPlaces_Returns503(string failure)
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        api.OpenMeteoPlaces.Respond = FailureNamed(failure);

        Assert.Equal(TimeSpan.FromMinutes(1), await AssertUnavailableAsync(api, Paris));
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetPlaces_WhenSourceFailsAfterSuccess_ReturnsLastPlacesAsStale(string failure)
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        var firstRetrieval = api.Clock.GetUtcNow();
        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1));
        api.OpenMeteoPlaces.Respond = FailureNamed(failure);

        var body = await GetOkAsync(api, Paris);

        Assert.True(body.GetProperty("stale").GetBoolean());
        Assert.Equal(firstRetrieval, body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.Equal("Paris", body.GetProperty("places")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task GetPlaces_WhenLastPlacesAreOver7DaysOld_Returns503()
    {
        await using var api = new ApiFactory();
        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));
        api.OpenMeteoPlaces.Respond = FailureNamed("down");

        await AssertUnavailableAsync(api, Paris);
    }

    [Fact]
    public async Task GetPlaces_WhenTheSearchIsDown_PausesSearchesButNotWeather()
    {
        await using var api = new ApiFactory();
        api.OpenMeteoPlaces.Respond = FailureNamed("down");
        await AssertUnavailableAsync(api, Paris);

        await AssertUnavailableAsync(api, $"{Route}?name=Lima");
        Assert.Equal(1, api.OpenMeteoPlaces.Calls);
        await GetOkAsync(api, "/v1/weather");
    }

    [Fact]
    public async Task GetPlaces_WhenOnlyTheForecastIsDown_StillAnswers()
    {
        await using var api = new ApiFactory();
        api.OpenMeteo.Respond = FailureNamed("down");
        await AssertUnavailableAsync(api, "/v1/weather");

        await GetOkAsync(api, Paris);
    }

    [Theory]
    [InlineData("/v1/weather", Paris)]
    [InlineData(Paris, "/v1/weather")]
    public async Task GetPlaces_WhenEitherServiceRefusesForQuota_PausesBoth(string first, string second)
    {
        await using var api = new ApiFactory();
        api.OpenMeteo.Respond = FailureNamed("error");
        api.OpenMeteoPlaces.Respond = FailureNamed("error");
        await AssertUnavailableAsync(api, first);

        Assert.Equal(TimeSpan.FromMinutes(1), await AssertUnavailableAsync(api, second));

        Assert.Equal(1, api.OpenMeteo.Calls + api.OpenMeteoPlaces.Calls);
    }

    // Criterion 5: weather and searches share the source's quota.

    [Theory]
    [InlineData("/v1/weather", Paris)]
    [InlineData(Paris, "/v1/weather")]
    public async Task GetPlaces_CountsTowardsTheSameRequestLimitAsWeather(string first, string second)
    {
        await using var api = new ApiFactory(("Weather:MaxSourceRequestsPerMinute", "1"));

        await GetOkAsync(api, first);

        Assert.Equal(TimeSpan.FromMinutes(1), await AssertUnavailableAsync(api, second));
    }

    // Criterion 6: privacy.

    [Fact]
    public async Task GetPlaces_NeverLogsTheName()
    {
        await using var api = new ApiFactory();
        using var logs = new RecordedLogs();
        await using var logged = api.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = logged.CreateClient();

        using var success = await client.GetAsync($"{Route}?name=Ambohimanga", Token);
        api.OpenMeteoPlaces.Respond = FailureNamed("down");
        using var failure = await client.GetAsync($"{Route}?name=Ambohidratrimo", Token);

        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("Ambohi", StringComparison.OrdinalIgnoreCase));
    }

    public static TheoryData<string> Failures => ["down", "error", "slow", "not json", "null", "wrong shape", "no usable row", "error with status 200"];

    private static Func<CancellationToken, Task<HttpResponseMessage>> FailureNamed(string name) => name switch
    {
        "down" => _ => throw new HttpRequestException("connection refused"),
        "error" => _ => FakeOpenMeteo.Json("{}", HttpStatusCode.TooManyRequests),
        "slow" => async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        }
        ,
        "not json" => _ => FakeOpenMeteo.Json("<html>"),
        "null" => _ => FakeOpenMeteo.Json("null"),
        "no usable row" => _ => FakeOpenMeteo.Json("""{"results":[{"title":"Paris","lat":48.85,"lon":2.35}]}"""),
        "error with status 200" => _ => FakeOpenMeteo.Json("""{"error":true,"reason":"Something went wrong."}"""),
        "wrong shape" => _ => FakeOpenMeteo.Json("""{"results":"none"}"""),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static async Task AssertBadRequestAsync(ApiFactory api, string url, string parameter, int sourceCalls = 0)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("errors").GetProperty(parameter)[0].GetString()));
        Assert.Equal(sourceCalls, api.OpenMeteoPlaces.Calls);
    }

    /// <returns>How long the response asks to wait.</returns>
    private static async Task<TimeSpan> AssertUnavailableAsync(ApiFactory api, string url)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(response.Headers.RetryAfter?.Delta);
        return response.Headers.RetryAfter.Delta.Value;
    }

    private static async Task<JsonElement> GetOkAsync(ApiFactory api, string url)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }
}
