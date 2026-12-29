using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace DailyApi.Tests.Weather;

public sealed class WeatherTests
{
    private const string Route = "/v1/weather";
    private const string Paris = $"{Route}?latitude=48.85&longitude=2.35";
    private const string Tokyo = $"{Route}?latitude=35.68&longitude=139.69";
    private const string Lima = $"{Route}?latitude=-12.05&longitude=-77.04";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Criterion 1: current conditions, 48 hours, 7 days and the source.

    [Fact]
    public async Task GetWeather_ReturnsCurrentConditions()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        Assert.Equal("Indian/Antananarivo", body.GetProperty("timeZone").GetString());
        var current = body.GetProperty("current");
        Assert.Equal("2026-12-24T18:00:00+03:00", current.GetProperty("time").GetString());
        Assert.Equal(27.5, current.GetProperty("temperature").GetDouble());
        Assert.Equal(31.6, current.GetProperty("feelsLike").GetDouble());
        Assert.Equal(51, current.GetProperty("humidity").GetDouble());
        Assert.Equal(7.8, current.GetProperty("windSpeed").GetDouble());
        Assert.Equal(81, current.GetProperty("windDirection").GetDouble());
        Assert.Equal("light-rain", current.GetProperty("condition").GetString());
        Assert.True(current.GetProperty("isDay").GetBoolean());
    }

    [Fact]
    public async Task GetWeather_ReturnsTheNext48Hours()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        var hours = body.GetProperty("hourly").EnumerateArray().ToList();
        Assert.Equal(48, hours.Count);
        Assert.Equal("2026-12-24T18:00:00+03:00", hours[0].GetProperty("time").GetString());
        Assert.Equal("2026-12-24T19:00:00+03:00", hours[1].GetProperty("time").GetString());
        Assert.Equal(25.5, hours[1].GetProperty("temperature").GetDouble());
        Assert.Equal("overcast", hours[1].GetProperty("condition").GetString());
        Assert.Equal(2, hours[1].GetProperty("precipitationChance").GetDouble()); // From the source's next row: see the test below.
        Assert.Equal(0.4, hours[1].GetProperty("precipitation").GetDouble());
        Assert.Equal(8.7, hours[1].GetProperty("windSpeed").GetDouble());
        Assert.Equal(83, hours[1].GetProperty("windDirection").GetDouble());
    }

    [Fact]
    public async Task GetWeather_PutsRainInTheHourItFalls()
    {
        // Open-Meteo gives the rain of 18:00 to 19:00 in its 19:00 row.
        await using var api = new ApiFactory();
        var forecast = FakeOpenMeteo.Forecast();
        forecast["hourly"]!["precipitation"]![1] = 5.5;
        forecast["hourly"]!["precipitation_probability"]![1] = 99;
        forecast["hourly"]!["weather_code"]![1] = 65;
        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(forecast);

        var body = await GetOkAsync(api, Route);

        var hour = body.GetProperty("hourly")[0];
        Assert.Equal("2026-12-24T18:00:00+03:00", hour.GetProperty("time").GetString());
        Assert.Equal(5.5, hour.GetProperty("precipitation").GetDouble());
        Assert.Equal(99, hour.GetProperty("precipitationChance").GetDouble());
        Assert.Equal("heavy-rain", hour.GetProperty("condition").GetString());
        Assert.Equal(26.5, hour.GetProperty("temperature").GetDouble());
        Assert.Equal("overcast", body.GetProperty("hourly")[1].GetProperty("condition").GetString());
    }

    [Fact]
    public async Task GetWeather_PutsFogInTheHourItIsSeen()
    {
        // Unlike rain, Open-Meteo gives fog and clouds for the exact time of the row.
        await using var api = new ApiFactory();
        var forecast = FakeOpenMeteo.Forecast();
        forecast["hourly"]!["weather_code"]![1] = 45;
        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(forecast);

        var body = await GetOkAsync(api, Route);

        Assert.Equal(
            ["overcast", "fog", "overcast"],
            body.GetProperty("hourly").EnumerateArray().Take(3).Select(hour => hour.GetProperty("condition").GetString()));
    }

    [Fact]
    public async Task GetWeather_WhenTheFirstHourIsOver_StartsWithThePresentOne()
    {
        // Open-Meteo does this where the time zone isn't a whole number of hours, such as in Nepal.
        await using var api = new ApiFactory();
        var forecast = FakeOpenMeteo.Forecast();
        forecast["current"]!["time"] = new DateTimeOffset(2026, 12, 24, 19, 0, 0, TimeSpan.FromHours(3)).ToUnixTimeSeconds();
        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(forecast);

        var body = await GetOkAsync(api, Route);

        var hours = body.GetProperty("hourly").EnumerateArray().ToList();
        Assert.Equal(48, hours.Count);
        Assert.Equal("2026-12-24T19:00:00+03:00", hours[0].GetProperty("time").GetString());
    }

    [Fact]
    public async Task GetWeather_ReturnsTheNext7Days()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        var days = body.GetProperty("daily").EnumerateArray().ToList();
        Assert.Equal(7, days.Count);
        Assert.Equal("2026-12-24", days[0].GetProperty("date").GetString());
        Assert.Equal("2026-12-30", days[6].GetProperty("date").GetString());
        Assert.Equal(18.7, days[0].GetProperty("minTemperature").GetDouble());
        Assert.Equal(28.1, days[0].GetProperty("maxTemperature").GetDouble());
        Assert.Equal("thunderstorm", days[0].GetProperty("condition").GetString());
        Assert.Equal(88, days[0].GetProperty("precipitationChance").GetDouble());
        Assert.Equal(3.1, days[0].GetProperty("precipitation").GetDouble());
        Assert.Equal("2026-12-24T05:00:00+03:00", days[0].GetProperty("sunrise").GetString());
        Assert.Equal("2026-12-24T18:30:00+03:00", days[0].GetProperty("sunset").GetString());
    }

    [Fact]
    public async Task GetWeather_CreditsTheSourceAndItsLicence()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        var source = body.GetProperty("source");
        Assert.Equal("Open-Meteo", source.GetProperty("name").GetString());
        Assert.Equal("https://open-meteo.com/", source.GetProperty("url").GetString());
        Assert.Equal("CC BY 4.0", source.GetProperty("licence").GetString());
        Assert.Equal("https://creativecommons.org/licenses/by/4.0/", source.GetProperty("licenceUrl").GetString());
        Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("changes").GetString()));
        Assert.Equal(api.Clock.GetUtcNow(), body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.False(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task Documentation_StatesWhatTheSourceRequiresOfConsumers()
    {
        await using var api = new ApiFactory();

        var document = await GetOkAsync(api, "/openapi/v1.json");

        var description = document.GetProperty("paths").GetProperty(Route).GetProperty("get").GetProperty("description").GetString();
        Assert.Contains("non-commercial", description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("https://open-meteo.com/", description, StringComparison.Ordinal);
        Assert.Contains("https://creativecommons.org/licenses/by/4.0/", description, StringComparison.Ordinal);
        Assert.Contains("clock change", description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Retry-After", description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Documentation_DescribesCoordinatesAsNumbersWithinLimits()
    {
        await using var api = new ApiFactory();

        var document = await GetOkAsync(api, "/openapi/v1.json");

        var schemas = document.GetProperty("paths").GetProperty(Route).GetProperty("get").GetProperty("parameters").EnumerateArray()
            .ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("schema"));
        Assert.Equal("number", schemas["latitude"].GetProperty("type").GetString());
        Assert.Equal(-90, schemas["latitude"].GetProperty("minimum").GetDouble());
        Assert.Equal(90, schemas["latitude"].GetProperty("maximum").GetDouble());
        Assert.Equal("number", schemas["longitude"].GetProperty("type").GetString());
        Assert.Equal(-180, schemas["longitude"].GetProperty("minimum").GetDouble());
        Assert.Equal(180, schemas["longitude"].GetProperty("maximum").GetDouble());
    }

    [Theory]
    [InlineData(0, "clear")]
    [InlineData(1, "mostly-clear")]
    [InlineData(2, "partly-cloudy")]
    [InlineData(3, "overcast")]
    [InlineData(45, "fog")]
    [InlineData(48, "freezing-fog")]
    [InlineData(51, "light-drizzle")]
    [InlineData(53, "drizzle")]
    [InlineData(55, "heavy-drizzle")]
    [InlineData(56, "light-freezing-drizzle")]
    [InlineData(57, "freezing-drizzle")]
    [InlineData(61, "light-rain")]
    [InlineData(63, "rain")]
    [InlineData(65, "heavy-rain")]
    [InlineData(66, "light-freezing-rain")]
    [InlineData(67, "freezing-rain")]
    [InlineData(71, "light-snow")]
    [InlineData(73, "snow")]
    [InlineData(75, "heavy-snow")]
    [InlineData(77, "snow-grains")]
    [InlineData(80, "light-showers")]
    [InlineData(81, "showers")]
    [InlineData(82, "heavy-showers")]
    [InlineData(85, "light-snow-showers")]
    [InlineData(86, "heavy-snow-showers")]
    [InlineData(95, "thunderstorm")]
    [InlineData(96, "thunderstorm-hail")]
    [InlineData(99, "thunderstorm-heavy-hail")]
    [InlineData(42, "unknown")]
    public async Task GetWeather_TranslatesEverySourceCodeToOurOwn(int code, string condition)
    {
        await using var api = new ApiFactory();
        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(ForecastWith("current", "weather_code", code));

        var body = await GetOkAsync(api, Route);

        Assert.Equal(condition, body.GetProperty("current").GetProperty("condition").GetString());
    }

    [Fact]
    public async Task GetWeather_WhenOneFigureIsMissing_ReturnsNullAndKeepsTheRest()
    {
        await using var api = new ApiFactory();
        var forecast = FakeOpenMeteo.Forecast();
        forecast["hourly"]!["precipitation_probability"]![2] = null; // Covers the hour that starts at row 1.
        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(forecast);

        var body = await GetOkAsync(api, Route);

        var hour = body.GetProperty("hourly")[1];
        Assert.Equal(JsonValueKind.Null, hour.GetProperty("precipitationChance").ValueKind);
        Assert.Equal(25.5, hour.GetProperty("temperature").GetDouble());
    }

    [Theory]
    [InlineData(0)] // Polar night: the source gives midnight for both.
    [InlineData(24)] // Midnight sun: from midnight to midnight.
    public async Task GetWeather_WhenTheSunDoesNotRiseOrSet_ReturnsNoSunriseOrSunset(int hoursOfSun)
    {
        await using var api = new ApiFactory();
        var forecast = FakeOpenMeteo.Forecast();
        var midnight = forecast["daily"]!["time"]![0]!.GetValue<long>();
        forecast["daily"]!["sunrise"]![0] = midnight;
        forecast["daily"]!["sunset"]![0] = midnight + (hoursOfSun * 3600);
        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(forecast);

        var body = await GetOkAsync(api, Route);

        var day = body.GetProperty("daily")[0];
        Assert.Equal(JsonValueKind.Null, day.GetProperty("sunrise").ValueKind);
        Assert.Equal(JsonValueKind.Null, day.GetProperty("sunset").ValueKind);
    }

    [Theory]
    [InlineData("2027-03-26T00:00:00+01:00", "2027-03-29T06:35:00+01:00")] // Clocks go forward on the 28th.
    [InlineData("2026-10-23T00:00:00+02:00", "2026-10-26T08:20:00+02:00")] // Clocks go back on the 25th.
    public async Task GetWeather_AfterAClockChange_KeepsTheCurrentOffsetAndTheRightDate(string firstDay, string sunriseAfterChange)
    {
        await using var api = new ApiFactory();
        var start = DateTimeOffset.Parse(firstDay, CultureInfo.InvariantCulture);
        var sunrise = DateTimeOffset.Parse(sunriseAfterChange, CultureInfo.InvariantCulture);
        var forecast = FakeOpenMeteo.Forecast();
        forecast["timezone"] = "Europe/Paris";
        forecast["utc_offset_seconds"] = (int)start.Offset.TotalSeconds;
        forecast["current"]!["time"] = start.AddDays(1).ToUnixTimeSeconds();
        for (var i = 0; i < 7; i++)
        {
            // Open-Meteo's days are always 24 hours apart.
            forecast["daily"]!["time"]![i] = start.AddDays(i).ToUnixTimeSeconds();
        }

        forecast["daily"]!["sunrise"]![3] = sunrise.ToUnixTimeSeconds();
        forecast["daily"]!["sunset"]![3] = sunrise.AddHours(11).ToUnixTimeSeconds();
        for (var i = 0; i < 50; i++)
        {
            forecast["hourly"]!["time"]![i] = start.AddDays(1).AddHours(i).ToUnixTimeSeconds();
        }

        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(forecast);

        var body = await GetOkAsync(api, Paris);

        var day = body.GetProperty("daily")[3];
        Assert.Equal(sunriseAfterChange[..10], day.GetProperty("date").GetString());
        Assert.Equal(sunriseAfterChange, day.GetProperty("sunrise").GetString());
        var hourAfterChange = start.AddDays(1).AddHours(47).ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
        Assert.Equal(hourAfterChange, body.GetProperty("hourly")[47].GetProperty("time").GetString());
    }

    // Criterion 2: the place.

    [Fact]
    public async Task GetWeather_WithoutCoordinates_ReturnsAntananarivo()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        Assert.Equal(-18.91, body.GetProperty("latitude").GetDouble());
        Assert.Equal(47.54, body.GetProperty("longitude").GetDouble());
        AssertRequested(api, "-18.91", "47.54");
    }

    [Fact]
    public async Task GetWeather_WithCoordinates_AsksForThemRoundedToTwoDecimals()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, $"{Route}?latitude=48.8534&longitude=2.3488");

        Assert.Equal(48.85, body.GetProperty("latitude").GetDouble());
        Assert.Equal(2.35, body.GetProperty("longitude").GetDouble());
        AssertRequested(api, "48.85", "2.35");
    }

    [Theory]
    [InlineData("latitude=90&longitude=180")]
    [InlineData("latitude=-90&longitude=-180")]
    [InlineData("latitude=0&longitude=0")]
    public async Task GetWeather_AtTheLimits_Returns200(string query)
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, $"{Route}?{query}");
    }

    [Theory]
    [InlineData("latitude=90.01&longitude=0", "latitude")]
    [InlineData("latitude=-90.01&longitude=0", "latitude")]
    [InlineData("latitude=0&longitude=180.01", "longitude")]
    [InlineData("latitude=0&longitude=-180.01", "longitude")]
    [InlineData("latitude=NaN&longitude=0", "latitude")]
    [InlineData("latitude=abc&longitude=0", "latitude")]
    [InlineData("latitude=48,85&longitude=0", "latitude")]
    [InlineData("latitude=48.85", "longitude")]
    [InlineData("longitude=2.35", "latitude")]
    public async Task GetWeather_WithBadCoordinates_Returns400NamingTheParameter(string query, string parameter)
    {
        await using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var response = await client.GetAsync($"{Route}?{query}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("errors").GetProperty(parameter)[0].GetString()));
        Assert.Equal(0, api.OpenMeteo.Calls);
    }

    // Criterion 3: cache.

    [Fact]
    public async Task GetWeather_ForNearbyCoordinatesWithin15Minutes_CallsTheSourceOnce()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, $"{Route}?latitude=48.8512&longitude=2.3488");
        api.Clock.Advance(TimeSpan.FromMinutes(14));
        await GetOkAsync(api, $"{Route}?latitude=48.8534&longitude=2.3522");

        Assert.Equal(1, api.OpenMeteo.Calls);
    }

    [Fact]
    public async Task GetWeather_After15Minutes_CallsTheSourceAgain()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromMinutes(15));
        var body = await GetOkAsync(api, Route);

        Assert.Equal(2, api.OpenMeteo.Calls);
        Assert.Equal(api.Clock.GetUtcNow(), body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.False(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task GetWeather_ForAnotherPlace_CallsTheSourceForIt()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Paris);
        await GetOkAsync(api, Tokyo);

        Assert.Equal(2, api.OpenMeteo.Calls);
        AssertRequested(api, "35.68", "139.69");
    }

    [Fact]
    public async Task GetWeather_WhenTheCacheIsFull_DropsTheLeastRecentlyUsedPlace()
    {
        await using var api = new ApiFactory(("Weather:MaxCachedPlaces", "2"));
        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromSeconds(1));
        await GetOkAsync(api, Tokyo);
        api.Clock.Advance(TimeSpan.FromSeconds(1));
        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromSeconds(1));
        await GetOkAsync(api, Lima);
        Assert.Equal(3, api.OpenMeteo.Calls);

        await GetOkAsync(api, Paris);
        Assert.Equal(3, api.OpenMeteo.Calls);

        await GetOkAsync(api, Tokyo);
        Assert.Equal(4, api.OpenMeteo.Calls);
    }

    [Fact]
    public async Task GetWeather_WhenUnknownPlacesFail_KeepsTheKnownWeather()
    {
        await using var api = new ApiFactory(("Weather:MaxCachedPlaces", "2"));
        await GetOkAsync(api, Paris);
        api.OpenMeteo.Respond = FailureNamed("down");
        await AssertUnavailableAsync(api, Tokyo);
        await AssertUnavailableAsync(api, Lima);
        api.Clock.Advance(TimeSpan.FromHours(1));

        var body = await GetOkAsync(api, Paris);

        Assert.True(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task GetWeather_WhenUnknownPlacesAreStillWaiting_KeepsTheKnownWeather()
    {
        await using var api = new ApiFactory(("Weather:MaxCachedPlaces", "2"));
        await GetOkAsync(api, Paris);
        await GetOkAsync(api, Tokyo);
        var bothAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.OpenMeteo.Respond = async _ =>
        {
            if (api.OpenMeteo.Calls == 4)
            {
                bothAsked.TrySetResult();
            }

            await release.Task;
            throw new HttpRequestException("connection refused");
        };

        var waiting = new[] { AssertUnavailableAsync(api, Lima), AssertUnavailableAsync(api, Route) };
        await bothAsked.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        release.SetResult();
        await Task.WhenAll(waiting);

        await GetOkAsync(api, Paris);
        await GetOkAsync(api, Tokyo);
        Assert.Equal(4, api.OpenMeteo.Calls);
    }

    [Fact]
    public async Task GetWeather_WithSimultaneousRequestsForOnePlace_CallsTheSourceOnce()
    {
        await using var api = new ApiFactory();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.OpenMeteo.Respond = async _ =>
        {
            await release.Task;
            return await FakeOpenMeteo.Json(FakeOpenMeteo.Forecast());
        };

        var requests = Enumerable.Range(0, 10).Select(_ => GetOkAsync(api, Route)).ToList();
        release.SetResult();
        await Task.WhenAll(requests);

        Assert.Equal(1, api.OpenMeteo.Calls);
    }

    // Criterion 4: the source is down, slow or sends nonsense.

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetWeather_WhenSourceFailsWithoutKnownWeather_Returns503(string failure)
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        api.OpenMeteo.Respond = FailureNamed(failure);

        await AssertUnavailableAsync(api, Route);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetWeather_WhenSourceFailsAfterSuccess_ReturnsLastWeatherAsStale(string failure)
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        var firstRetrieval = api.Clock.GetUtcNow();
        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromHours(6) - TimeSpan.FromMinutes(1));
        api.OpenMeteo.Respond = FailureNamed(failure);

        var body = await GetOkAsync(api, Route);

        Assert.True(body.GetProperty("stale").GetBoolean());
        Assert.Equal(firstRetrieval, body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.Equal(27.5, body.GetProperty("current").GetProperty("temperature").GetDouble());
    }

    [Fact]
    public async Task GetWeather_WhenLastWeatherIsOver6HoursOld_Returns503()
    {
        await using var api = new ApiFactory();
        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromHours(6) + TimeSpan.FromMinutes(1));
        api.OpenMeteo.Respond = FailureNamed("down");

        await AssertUnavailableAsync(api, Route);
    }

    [Fact]
    public async Task GetWeather_WhenSourceIsDown_StillAnswersForKnownPlacesOnly()
    {
        await using var api = new ApiFactory();
        await GetOkAsync(api, Paris);
        api.OpenMeteo.Respond = FailureNamed("down");

        await AssertUnavailableAsync(api, Tokyo);
        var body = await GetOkAsync(api, Paris);

        Assert.False(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task GetWeather_AfterAFailure_WaitsBeforeTryingAgainThenRecovers()
    {
        await using var api = new ApiFactory();
        api.OpenMeteo.Respond = FailureNamed("down");
        await AssertUnavailableAsync(api, Route);
        await AssertUnavailableAsync(api, Route);
        Assert.Equal(1, api.OpenMeteo.Calls);

        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(FakeOpenMeteo.Forecast());
        api.Clock.Advance(TimeSpan.FromMinutes(1));
        var body = await GetOkAsync(api, Route);

        Assert.False(body.GetProperty("stale").GetBoolean());
        Assert.Equal(2, api.OpenMeteo.Calls);
    }

    [Fact]
    public async Task GetWeather_WhenClientGivesUp_FinishesTheSameCallForTheNextOne()
    {
        await using var api = new ApiFactory();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.OpenMeteo.Respond = async token =>
        {
            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return await FakeOpenMeteo.Json(FakeOpenMeteo.Forecast());
        };
        using var client = api.CreateClient();
        using var impatience = new CancellationTokenSource();

        var abandoned = client.GetAsync(Route, impatience.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        await impatience.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        var next = GetOkAsync(api, Route);
        release.SetResult();
        await next;

        Assert.Equal(1, api.OpenMeteo.Calls);
    }

    [Fact]
    public async Task GetWeather_WhenSourceIsSlowAndWeatherIsKnown_AnswersWithoutWaitingForIt()
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:01:00"), ("Weather:RefreshWait", "00:00:00.100"));
        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromHours(1));
        api.OpenMeteo.Respond = FailureNamed("slow");

        var body = await GetOkAsync(api, Route).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.True(body.GetProperty("stale").GetBoolean());
    }

    [Theory]
    [InlineData("down")]
    [InlineData("slow")]
    [InlineData("error")]
    [InlineData("server error")]
    [InlineData("cut off")]
    public async Task GetWeather_WhenTheWholeSourceFails_PausesCallsForEveryPlace(string failure)
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        api.OpenMeteo.Respond = FailureNamed(failure);
        await AssertUnavailableAsync(api, Paris);

        Assert.Equal(TimeSpan.FromSeconds(60), await AssertUnavailableAsync(api, Tokyo));
        api.Clock.Advance(TimeSpan.FromSeconds(45));
        Assert.Equal(TimeSpan.FromSeconds(15), await AssertUnavailableAsync(api, Lima));
        Assert.Equal(1, api.OpenMeteo.Calls);

        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(FakeOpenMeteo.Forecast());
        api.Clock.Advance(TimeSpan.FromSeconds(15));
        await GetOkAsync(api, Tokyo);
    }

    [Fact]
    public async Task GetWeather_WhenOnlyOnePlaceHasUnusableData_StillAsksForOthers()
    {
        await using var api = new ApiFactory();
        api.OpenMeteo.Respond = FailureNamed("no days");
        await AssertUnavailableAsync(api, Paris);
        api.OpenMeteo.Respond = _ => FakeOpenMeteo.Json(FakeOpenMeteo.Forecast());

        await GetOkAsync(api, Tokyo);
    }

    // Criterion 5: the source's quota.

    [Theory]
    [InlineData("Weather:MaxSourceRequestsPerMinute", 60)]
    [InlineData("Weather:MaxSourceRequestsPerHour", 60 * 60)]
    [InlineData("Weather:MaxSourceRequestsPerDay", 24 * 60 * 60)]
    public async Task GetWeather_WhenTheRequestLimitIsReached_StopsAskingUntilTheOldestRequestExpires(string setting, int seconds)
    {
        await using var api = new ApiFactory((setting, "2"));
        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromSeconds(10));
        await GetOkAsync(api, Tokyo);

        Assert.Equal(TimeSpan.FromSeconds(seconds - 10), await AssertUnavailableAsync(api, Lima));
        Assert.Equal(2, api.OpenMeteo.Calls);

        api.Clock.Advance(TimeSpan.FromSeconds(seconds - 10));
        await GetOkAsync(api, Lima);
        await AssertUnavailableAsync(api, $"{Route}?latitude=1&longitude=1");
        Assert.Equal(3, api.OpenMeteo.Calls);
    }

    [Fact]
    public async Task GetWeather_WhenTheRequestLimitIsReached_ReturnsKnownWeatherAsStale()
    {
        await using var api = new ApiFactory(("Weather:MaxSourceRequestsPerDay", "1"));
        await GetOkAsync(api, Paris);
        api.Clock.Advance(TimeSpan.FromHours(1));

        var body = await GetOkAsync(api, Paris);

        Assert.True(body.GetProperty("stale").GetBoolean());
        Assert.Equal(1, api.OpenMeteo.Calls);
    }

    [Fact]
    public async Task GetWeather_ByDefault_Allows200RequestsAMinute1500AnHourAnd3000ADay()
    {
        await using var api = new ApiFactory(("RateLimit:RequestsPerMinute", "100000"));
        using var client = api.CreateClient();
        var place = 0;

        // Asks for new places until refused, and returns how many were accepted.
        async Task<int> AskUntilRefusedAsync()
        {
            for (var accepted = 0; ; accepted++, place++)
            {
                var url = string.Create(CultureInfo.InvariantCulture, $"{Route}?latitude={place / 100 * 0.01}&longitude={place % 100 * 0.01}");
                using var response = await client.GetAsync(url, Token);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
                    return accepted;
                }
            }
        }

        async Task<int> AskForEightMinutesAsync()
        {
            var accepted = 0;
            for (var minute = 0; minute < 8; minute++)
            {
                accepted += await AskUntilRefusedAsync();
                api.Clock.Advance(TimeSpan.FromMinutes(1));
            }

            return accepted;
        }

        Assert.Equal(200, await AskUntilRefusedAsync());
        api.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1300, await AskForEightMinutesAsync());
        api.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(1500, await AskForEightMinutesAsync());
        api.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(0, await AskUntilRefusedAsync());
    }

    // Criterion 6: privacy.

    [Fact]
    public async Task GetWeather_NeverLogsTheCoordinates()
    {
        await using var api = new ApiFactory();
        using var logs = new RecordedLogs();
        await using var logged = api.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var client = logged.CreateClient();

        using var success = await client.GetAsync($"{Route}?latitude=48.8534&longitude=2.3488", Token);
        api.OpenMeteo.Respond = FailureNamed("down");
        using var failure = await client.GetAsync($"{Route}?latitude=35.6812&longitude=139.6917", Token);

        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        Assert.Contains(logs.Lines, line => line.Contains("Weather source failed", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("48.85", StringComparison.Ordinal) || line.Contains("35.68", StringComparison.Ordinal));
    }

    public static TheoryData<string> Failures => ["down", "error", "slow", "not json", "null", "empty", "no current", "no hours", "uneven hours", "no days"];

    private static Func<CancellationToken, Task<HttpResponseMessage>> FailureNamed(string name) => name switch
    {
        "down" => _ => throw new HttpRequestException("connection refused"),
        "error" => _ => FakeOpenMeteo.Json("""{"error":true,"reason":"Daily API request limit exceeded."}""", HttpStatusCode.TooManyRequests),
        "cut off" => _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new CutOffStream()) }),
        "server error" => _ => FakeOpenMeteo.Json("{}", HttpStatusCode.InternalServerError),
        "slow" => async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        }
        ,
        "not json" => _ => FakeOpenMeteo.Json("<html>"),
        "null" => _ => FakeOpenMeteo.Json("null"),
        "empty" => _ => FakeOpenMeteo.Json("{}"),
        "no current" => _ => FakeOpenMeteo.Json(ForecastWithout("current")),
        "no hours" => _ => FakeOpenMeteo.Json(ForecastWithout("hourly")),
        "uneven hours" => _ => FakeOpenMeteo.Json(ForecastWith("hourly", "temperature_2m", new JsonArray(20.5))),
        "no days" => _ => FakeOpenMeteo.Json(ForecastWithout("daily")),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    /// <summary>An answer whose connection is lost while it is being read.</summary>
    private sealed class CutOffStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new HttpIOException(HttpRequestError.ResponseEnded);
    }

    private static JsonObject ForecastWith(string section, string field, JsonNode value)
    {
        var forecast = FakeOpenMeteo.Forecast();
        forecast[section]![field] = value;
        return forecast;
    }

    private static JsonObject ForecastWithout(string section)
    {
        var forecast = FakeOpenMeteo.Forecast();
        forecast.Remove(section);
        return forecast;
    }

    private static void AssertRequested(ApiFactory api, string latitude, string longitude)
    {
        var uri = api.OpenMeteo.Requests.Last();
        Assert.Equal("https://api.open-meteo.com/v1/forecast", uri.GetLeftPart(UriPartial.Path));
        var query = HttpUtility.ParseQueryString(uri.Query);
        Assert.Equal(latitude, query["latitude"]);
        Assert.Equal(longitude, query["longitude"]);
        Assert.Equal("unixtime", query["timeformat"]);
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
