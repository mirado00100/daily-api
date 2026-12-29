using System.Net;
using System.Text.Json;

namespace DailyApi.Tests.Weather;

public sealed class AlertsTests
{
    private const string Route = "/v1/weather/alerts";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Criterion 1: the alert as its issuer wrote it, and the source.

    [Fact]
    public async Task GetAlerts_ReturnsTheAlertAsWritten()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1")
        {
            Details = """
                <cap:senderName>Météo Madagascar</cap:senderName>
                <cap:headline>Strong wind</cap:headline>
                <cap:description>Winds of 45/55 km/h.</cap:description>
                <cap:instruction>Stay inside.</cap:instruction>
                <cap:web>http://www.meteomadagascar.mg/vigilance</cap:web>
                <cap:contact>+261 00 / someone@example.org</cap:contact>
                """,
        });

        var body = await GetOkAsync(api, Route);

        Assert.True(body.GetProperty("covered").GetBoolean());
        var alert = Assert.Single(body.GetProperty("alerts").EnumerateArray());
        Assert.Equal("urn:1", alert.GetProperty("id").GetString());
        Assert.Equal("en", alert.GetProperty("language").GetString());
        Assert.Equal("Strong wind", alert.GetProperty("event").GetString());
        Assert.Equal("moderate", alert.GetProperty("severity").GetString());
        Assert.Equal("immediate", alert.GetProperty("urgency").GetString());
        Assert.Equal("observed", alert.GetProperty("certainty").GetString());
        Assert.Equal("Strong wind", alert.GetProperty("headline").GetString());
        Assert.Equal("Winds of 45/55 km/h.", alert.GetProperty("description").GetString());
        Assert.Equal("Stay inside.", alert.GetProperty("instruction").GetString());
        Assert.Equal("Central highlands", alert.GetProperty("area").GetString());
        Assert.Equal("Météo Madagascar", alert.GetProperty("issuer").GetString());
        Assert.Equal("http://www.meteomadagascar.mg/vigilance", alert.GetProperty("url").GetString());
        Assert.Equal("2026-12-24T10:00:00+03:00", alert.GetProperty("sent").GetString());
        Assert.Equal("2026-12-24T12:00:00+03:00", alert.GetProperty("onset").GetString());
        Assert.Equal("2026-12-25T00:00:00+03:00", alert.GetProperty("expires").GetString());
        Assert.DoesNotContain("someone@example.org", body.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAlerts_WithOnlyRequiredDetails_ReturnsNullForTheOthers()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Onset = null });

        var alert = Assert.Single(await GetAlertsAsync(api, Route));

        Assert.All(
            ["onset", "headline", "description", "instruction", "issuer", "url"],
            field => Assert.Equal(JsonValueKind.Null, alert.GetProperty(field).ValueKind));
    }

    [Fact]
    public async Task GetAlerts_CreditsTheSource()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        var source = body.GetProperty("source");
        Assert.Equal("Météo Madagascar", source.GetProperty("name").GetString());
        Assert.Equal("http://www.meteomadagascar.mg/", source.GetProperty("url").GetString());
        Assert.Equal("Public domain", source.GetProperty("licence").GetString());
        Assert.Equal(api.Clock.GetUtcNow(), body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.False(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task Documentation_ExplainsWhatAnEmptyListMeans()
    {
        await using var api = new ApiFactory();

        var document = await GetOkAsync(api, "/openapi/v1.json");

        var description = document.GetProperty("paths").GetProperty(Route).GetProperty("get").GetProperty("description").GetString();
        Assert.Contains("Madagascar", description, StringComparison.Ordinal);
        Assert.Contains("`covered` is `false`", description, StringComparison.Ordinal);
        Assert.Contains("official", description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Retry-After", description, StringComparison.Ordinal);
        Assert.Contains("French feed can't be read", description, StringComparison.Ordinal);
    }

    // Criterion 2: "no alert" and "not covered" are different answers.

    [Fact]
    public async Task GetAlerts_WhenNoneIsActive_ReturnsAnEmptyList()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        Assert.True(body.GetProperty("covered").GetBoolean());
        Assert.Empty(body.GetProperty("alerts").EnumerateArray());
        Assert.Equal(-18.91, body.GetProperty("latitude").GetDouble());
        Assert.Equal(47.54, body.GetProperty("longitude").GetDouble());
    }

    [Theory]
    [InlineData("-12.78", "45.23")] // Mayotte
    [InlineData("-11.70", "43.26")] // Moroni, Comoros
    [InlineData("-20.88", "55.45")] // Saint-Denis, Réunion
    [InlineData("-25.97", "32.57")] // Maputo, Mozambique
    [InlineData("48.85", "2.35")] // Paris
    public async Task GetAlerts_OutsideMadagascar_SaysNotCoveredInsteadOfNoAlert(string latitude, string longitude)
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, $"{Route}?latitude={latitude}&longitude={longitude}");

        Assert.False(body.GetProperty("covered").GetBoolean());
        Assert.All(["alerts", "source", "retrievedAt"], field => Assert.Equal(JsonValueKind.Null, body.GetProperty(field).ValueKind));
        Assert.Empty(api.AlertFeeds.Requests);
    }

    [Theory]
    [InlineData("-11.95", "49.27")] // Cape Ambre, the northern tip
    [InlineData("-13.40", "48.27")] // Nosy Be
    [InlineData("-15.27", "50.49")] // Cape East
    [InlineData("-17.00", "49.85")] // Sainte-Marie
    [InlineData("-16.20", "44.45")] // Cape Saint-André
    [InlineData("-18.06", "44.03")] // Maintirano
    [InlineData("-22.07", "43.25")] // Andavadoaka
    [InlineData("-23.35", "43.67")] // Toliara
    [InlineData("-25.60", "45.17")] // Cape Sainte-Marie, the southern tip
    [InlineData("-25.03", "46.99")] // Taolagnaro
    [InlineData("-26.35", "45.20")] // At sea, inside the area of a real strong wind alert.
    public async Task GetAlerts_AllAroundMadagascar_IsCovered(string latitude, string longitude)
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, $"{Route}?latitude={latitude}&longitude={longitude}");

        Assert.True(body.GetProperty("covered").GetBoolean());
    }

    [Theory]
    [InlineData("latitude=-18.9", "longitude")]
    [InlineData("latitude=91&longitude=47", "latitude")]
    [InlineData("language=de", "language")]
    public async Task GetAlerts_WithBadInput_Returns400NamingTheParameter(string query, string parameter)
    {
        await using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var response = await client.GetAsync($"{Route}?{query}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("errors").GetProperty(parameter)[0].GetString()));
    }

    // Criterion 3: only alerts for that exact place.

    [Theory]
    [InlineData("-18.001", "47.5", true)]
    [InlineData("-17.999", "47.5", false)] // Would be inside if rounded to two decimals.
    [InlineData("-19", "47.999", true)]
    [InlineData("-19", "48.001", false)]
    public async Task GetAlerts_UsesTheExactCoordinates(string latitude, string longitude, bool inside)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1"));

        var alerts = await GetAlertsAsync(api, $"{Route}?latitude={latitude}&longitude={longitude}");

        Assert.Equal(inside ? 1 : 0, alerts.Count);
    }

    [Theory]
    [InlineData($"<cap:polygon>{FakeAlert.FarSouth}</cap:polygon>", false)]
    [InlineData($"<cap:polygon>{FakeAlert.FarSouth}</cap:polygon><cap:polygon>{FakeAlert.AroundAntananarivo}</cap:polygon>", true)]
    [InlineData("<cap:circle>-18.9,47.5 10</cap:circle>", true)]
    [InlineData("<cap:circle>-20.5,47.5 10</cap:circle>", false)]
    [InlineData("<cap:circle>-24,45 0</cap:circle>", true)] // A single point stands for an area that wasn't drawn.
    [InlineData($"<cap:polygon>{FakeAlert.FarSouth}</cap:polygon><cap:circle>-24,45 0.0</cap:circle>", false)]
    [InlineData("", true)] // No shape at all: better one alert too many than a missing one.
    public async Task GetAlerts_ReadsEveryKindOfArea(string shapes, bool included)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Areas = $"<cap:area><cap:areaDesc>Somewhere</cap:areaDesc>{shapes}</cap:area>" });

        Assert.Equal(included ? 1 : 0, (await GetAlertsAsync(api, Route)).Count);
    }

    // Criterion 4: only alerts that count now. The clock starts at 18:00 in Madagascar.

    [Theory]
    [InlineData("2026-12-24T12:00:00+03:00", "2026-12-24T18:00:01+03:00", true)]
    [InlineData("2026-12-24T12:00:00+03:00", "2026-12-24T18:00:00+03:00", false)]
    [InlineData("2026-12-26T12:00:00+03:00", "2026-12-27T00:00:00+03:00", true)] // Announced for later.
    public async Task GetAlerts_LeavesOutExpiredOnesAndKeepsUpcomingOnes(string onset, string expires, bool included)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Onset = onset, Expires = expires });

        Assert.Equal(included ? 1 : 0, (await GetAlertsAsync(api, Route)).Count);
    }

    [Theory]
    [InlineData("2026-12-23T18:00:01+03:00", true)]
    [InlineData("2026-12-23T18:00:00+03:00", false)]
    public async Task GetAlerts_WithoutAnExpiry_KeepsTheAlertForADay(string sent, bool included)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Sent = sent, Onset = null, Expires = null });

        Assert.Equal(included ? 1 : 0, (await GetAlertsAsync(api, Route)).Count);
    }

    [Theory]
    [InlineData("2026-12-23T18:00:01+03:00", true)]
    [InlineData("2026-12-23T18:00:00+03:00", false)]
    [InlineData("2026-12-26T12:00:00+03:00", true)]
    public async Task GetAlerts_WithoutAnExpiry_CountsTheDayFromTheStartOfTheEvent(string onset, bool included)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Sent = "2026-12-20T10:00:00+03:00", Onset = onset, Expires = null });

        Assert.Equal(included ? 1 : 0, (await GetAlertsAsync(api, Route)).Count);
    }

    [Theory]
    [InlineData("Ack")]
    [InlineData("Error")]
    public async Task GetAlerts_WhenAMessageOnlyMentionsAnAlert_KeepsTheAlert(string type)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:2") { Type = type, Replaces = ["urn:1"] });

        Assert.Equal(["urn:1"], (await GetAlertsAsync(api, Route)).Select(alert => alert.GetProperty("id").GetString()));
    }

    [Theory]
    [InlineData("actual", "Public", "Alert")]
    [InlineData("Actual", "PUBLIC", "Alert")]
    [InlineData("Actual", "Public", "alert")]
    public async Task GetAlerts_IgnoresCaseInTheKindOfMessage(string status, string scope, string type)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Status = status, Scope = scope, Type = type });

        Assert.Single(await GetAlertsAsync(api, Route));
    }

    [Fact]
    public async Task GetAlerts_WhenATestMessageIsUnreadable_StillReturnsTheOthers()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:2") { Status = "Test", Expires = "tomorrow", Areas = "<cap:area><cap:polygon>x</cap:polygon></cap:area>" });

        Assert.Single(await GetAlertsAsync(api, Route));
    }

    [Fact]
    public async Task GetAlerts_WhenAnAlertExpiresInTheCache_StopsReturningIt()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Expires = "2026-12-24T18:02:00+03:00" });
        Assert.Single(await GetAlertsAsync(api, Route));

        api.Clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Empty(await GetAlertsAsync(api, Route));
    }

    [Theory]
    [InlineData("Update", new[] { "urn:2" })]
    [InlineData("Cancel", new string[0])]
    public async Task GetAlerts_WhenAnAlertIsReplacedOrCancelled_LeavesItOut(string type, string[] expected)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:2") { Type = type, Replaces = ["urn:0", "urn:1"] });
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1"));

        Assert.Equal(expected, (await GetAlertsAsync(api, Route)).Select(alert => alert.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task GetAlerts_WhenAnUpdateReusesTheIdentifier_KeepsTheUpdate()
    {
        await using var api = new ApiFactory();
        var old = new FakeAlert("urn:1") { Event = "Old", Sent = "2026-12-24T09:00:00+03:00" };
        api.AlertFeeds.Alerts.Add(old);
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1")
        {
            Event = "New",
            Url = FakeAlertFeeds.UrlOf(old with { Id = "update" }),
            Type = "Update",
            Replaces = ["urn:1"],
            ReplacedSent = old.Sent,
        });

        Assert.Equal(["New"], (await GetAlertsAsync(api, Route)).Select(alert => alert.GetProperty("event").GetString()));
    }

    [Theory]
    [InlineData("2026-12-24T07:00:00Z")] // The same moment, in UTC.
    [InlineData("2026-12-24T10:00:00")]
    [InlineData("2026-12-24T10:00:01+03:00")]
    public async Task GetAlerts_WhenAReferenceHasAnUnexpectedDate_StillCancelsTheAlert(string date)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:2") { Type = "Cancel", Replaces = ["urn:1"], ReplacedSent = date });

        Assert.Empty(await GetAlertsAsync(api, Route));
    }

    [Fact]
    public async Task GetAlerts_WhenAnUpdateNamesItself_KeepsIt()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Type = "Update", Replaces = ["urn:1"] });

        Assert.Single(await GetAlertsAsync(api, Route));
    }

    [Fact]
    public async Task GetAlerts_LeavesOutTestsAndPrivateMessages()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Status = "Exercise" });
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:2") { Status = "Test" });
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:3") { Scope = "Restricted" });

        Assert.Empty(await GetAlertsAsync(api, Route));
    }

    // Criterion 5: language.

    [Theory]
    [InlineData("", new[] { "fr", "en" })]
    [InlineData("?language=fr", new[] { "fr", "en" })]
    [InlineData("?language=EN", new[] { "en", "fr" })]
    public async Task GetAlerts_PutsTheRequestedLanguageFirstAndHidesNothing(string query, string[] languages)
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:en"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:fr") { Language = "fr" });

        Assert.Equal(languages, (await GetAlertsAsync(api, Route + query)).Select(alert => alert.GetProperty("language").GetString()));
    }

    [Fact]
    public async Task GetAlerts_InOneLanguage_PutsTheMostSevereFirst()
    {
        await using var api = new ApiFactory();
        foreach (var severity in new[] { "Unknown", "Minor", "Extreme", "Moderate", "Severe", "Nonsense" })
        {
            api.AlertFeeds.Alerts.Add(new FakeAlert($"urn:{severity}") { Severity = severity });
        }

        Assert.Equal(
            ["extreme", "severe", "moderate", "minor", "unknown", "unknown"],
            (await GetAlertsAsync(api, Route)).Select(alert => alert.GetProperty("severity").GetString()));
    }

    [Fact]
    public async Task GetAlerts_WhenOnlyTheFrenchFeedFails_StillReturnsEnglishAlerts()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1"));
        api.AlertFeeds.Overrides[FakeAlertFeeds.FrenchFeed] = _ => FakeAlertFeeds.Xml("", HttpStatusCode.NotFound);

        Assert.Single(await GetAlertsAsync(api, Route));
    }

    [Fact]
    public async Task GetAlerts_WhenTheFrenchFeedLinksToAnEnglishAlert_StillReturnsEnglishAlerts()
    {
        await using var api = new ApiFactory();
        var english = new FakeAlert("urn:1");
        api.AlertFeeds.Alerts.Add(english);
        api.AlertFeeds.Overrides[FakeAlertFeeds.FrenchFeed] = _ =>
            FakeAlertFeeds.Xml($"<rss><channel><item><link>{FakeAlertFeeds.UrlOf(english)}</link></item></channel></rss>");

        Assert.Single(await GetAlertsAsync(api, Route));
    }

    [Fact]
    public async Task GetAlerts_WhenTheFrenchFeedIsSlow_DoesNotWaitForIt()
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:01:00"), ("Weather:RefreshWait", "00:00:00.100"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1"));
        api.AlertFeeds.Overrides[FakeAlertFeeds.FrenchFeed] = async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        };

        Assert.Single(await GetAlertsAsync(api, Route).WaitAsync(TimeSpan.FromSeconds(10), Token));
    }

    [Fact]
    public async Task GetAlerts_WhenAFrenchAlertIsSlow_KeepsTheOthersForTheNextRefresh()
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:01:00"));
        var quick = new FakeAlert("urn:quick") { Language = "fr" };
        var slow = new FakeAlert("urn:slow") { Language = "fr" };
        api.AlertFeeds.Alerts.AddRange([quick, slow]);
        api.AlertFeeds.Overrides[FakeAlertFeeds.UrlOf(slow)] = async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        };
        await GetOkAsync(api, Route);

        api.AlertFeeds.Overrides.Clear();
        api.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(2, (await GetAlertsAsync(api, Route)).Count);
        Assert.Single(api.AlertFeeds.Requests, FakeAlertFeeds.UrlOf(quick));
    }

    [Fact]
    public async Task GetAlerts_WhenTheFrenchFeedIsSlowAfterSuccess_ReturnsNewEnglishAlertsAtOnce()
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:01:00"), ("Weather:RefreshWait", "00:00:02"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:fr") { Language = "fr" });
        await GetOkAsync(api, Route);
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:new"));
        api.AlertFeeds.Overrides[FakeAlertFeeds.FrenchFeed] = async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        };
        api.Clock.Advance(TimeSpan.FromMinutes(5));

        var body = await GetOkAsync(api, Route);

        Assert.False(body.GetProperty("stale").GetBoolean());
        Assert.Equal(["urn:fr", "urn:new"], body.GetProperty("alerts").EnumerateArray().Select(alert => alert.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task GetAlerts_TheFirstTime_GivesTheFrenchFeedMoreTime()
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:01:00"), ("Weather:RefreshWait", "00:00:02"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:fr") { Language = "fr" });
        api.AlertFeeds.Overrides[FakeAlertFeeds.FrenchFeed] = async token =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(1200), token);
            return await FakeAlertFeeds.Xml(
                $"<rss><channel><item><link>{FakeAlertFeeds.UrlOf(api.AlertFeeds.Alerts[0])}</link></item></channel></rss>");
        };

        Assert.Single(await GetAlertsAsync(api, Route));
    }

    [Fact]
    public async Task GetAlerts_WhenTheEnglishFeedFails_StopsReadingTheFrenchOne()
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:01:00"));
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.AlertFeeds.Overrides[FakeAlertFeeds.EnglishFeed] = _ => FakeAlertFeeds.Xml("", HttpStatusCode.InternalServerError);
        api.AlertFeeds.Overrides[FakeAlertFeeds.FrenchFeed] = async token =>
        {
            using var registration = token.Register(stopped.SetResult);
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        };

        await AssertUnavailableAsync(api, Route);

        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
    }

    [Fact]
    public async Task GetAlerts_WhenTheFrenchFeedFailsAfterSuccess_KeepsItsLastAlertsForAnHour()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:fr") { Language = "fr" });
        await GetOkAsync(api, Route);
        api.AlertFeeds.Overrides[FakeAlertFeeds.FrenchFeed] = _ => FakeAlertFeeds.Xml("", HttpStatusCode.NotFound);

        api.Clock.Advance(TimeSpan.FromMinutes(59));
        Assert.Single(await GetAlertsAsync(api, Route));

        api.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Empty(await GetAlertsAsync(api, Route));
    }

    // Criterion 6: cache.

    [Fact]
    public async Task GetAlerts_Within5Minutes_ReadsTheFeedOnceForAllPlaces()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(1));
        await GetOkAsync(api, $"{Route}?latitude=-23.35&longitude=43.67&language=en");

        Assert.Single(api.AlertFeeds.Requests, FakeAlertFeeds.EnglishFeed);
    }

    [Fact]
    public async Task GetAlerts_After5Minutes_FindsNewAlertsWithoutReadingOldOnesAgain()
    {
        await using var api = new ApiFactory();
        var old = new FakeAlert("urn:1");
        api.AlertFeeds.Alerts.Add(old);
        await GetOkAsync(api, Route);

        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:2"));
        api.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(2, (await GetAlertsAsync(api, Route)).Count);
        Assert.Single(api.AlertFeeds.Requests, FakeAlertFeeds.UrlOf(old));
    }

    // Criterion 7: never say "no alert" when we don't know.

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetAlerts_WhenAnythingCannotBeRead_Returns503(string failure)
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        Break(api, failure);

        await AssertUnavailableAsync(api, Route);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetAlerts_WhenSourceFailsAfterSuccess_ReturnsLastAlertsAsStaleForAnHour(string failure)
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:known"));
        var firstRetrieval = api.Clock.GetUtcNow();
        await GetOkAsync(api, Route);
        Break(api, failure);

        api.Clock.Advance(TimeSpan.FromMinutes(59));
        var body = await GetOkAsync(api, Route);
        Assert.True(body.GetProperty("stale").GetBoolean());
        Assert.Equal(firstRetrieval, body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.Equal("urn:known", Assert.Single(body.GetProperty("alerts").EnumerateArray()).GetProperty("id").GetString());

        api.Clock.Advance(TimeSpan.FromMinutes(2));
        await AssertUnavailableAsync(api, Route);
    }

    [Fact]
    public async Task GetAlerts_WhenManyFilesAreSlow_LimitsTheWholeWaitAndNotEachFile()
    {
        await using var api = new ApiFactory(("Weather:Timeout", "00:00:01"));
        for (var i = 0; i < 24; i++)
        {
            var alert = new FakeAlert($"urn:{i}");
            api.AlertFeeds.Alerts.Add(alert);
            api.AlertFeeds.Overrides[FakeAlertFeeds.UrlOf(alert)] = async token =>
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), token);
                return await FakeAlertFeeds.Xml(alert.ToXml());
            };
        }

        await AssertUnavailableAsync(api, Route);
    }

    [Fact]
    public async Task GetAlerts_WhenAnAlertIsOnAnotherServer_DoesNotGoThere()
    {
        await using var api = new ApiFactory();
        api.AlertFeeds.Alerts.Add(new FakeAlert("urn:1") { Url = "http://169.254.169.254/latest/meta-data" });

        await AssertUnavailableAsync(api, Route);

        Assert.DoesNotContain(api.AlertFeeds.Requests, url => url.Contains("169.254", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetAlerts_WhenTheOpenMeteoLimitIsReached_StillAnswers()
    {
        await using var api = new ApiFactory(("Weather:MaxSourceRequestsPerDay", "1"));
        await GetOkAsync(api, "/v1/weather");

        await GetOkAsync(api, Route);
    }

    public static TheoryData<string> Failures =>
        ["feed down", "feed error", "feed slow", "feed not xml", "feed is a web page", "alert missing", "alert not xml", "alert without details", "alert with bad date", "alert with a date without offset", "alert with bad polygon", "alert with a DTD", "alert with unknown status", "alert with unknown scope", "alert with unknown type"];

    private static void Break(ApiFactory api, string failure)
    {
        var broken = new FakeAlert("urn:broken");
        var file = FakeAlertFeeds.UrlOf(broken);
        Func<CancellationToken, Task<HttpResponseMessage>> Answer(string body) => _ => FakeAlertFeeds.Xml(body);
        (string Url, Func<CancellationToken, Task<HttpResponseMessage>> Respond) change = failure switch
        {
            "feed down" => (FakeAlertFeeds.EnglishFeed, _ => throw new HttpRequestException("connection refused")),
            "feed error" => (FakeAlertFeeds.EnglishFeed, _ => FakeAlertFeeds.Xml("", HttpStatusCode.InternalServerError)),
            "feed slow" => (FakeAlertFeeds.EnglishFeed, async token =>
            {
                await Task.Delay(Timeout.Infinite, token);
                throw new InvalidOperationException("unreachable");
            }
            ),
            "feed not xml" => (FakeAlertFeeds.EnglishFeed, Answer("oops")),
            "feed is a web page" => (FakeAlertFeeds.EnglishFeed, Answer("<html><body>Moved</body></html>")),
            "alert missing" => (file, _ => FakeAlertFeeds.Xml("", HttpStatusCode.NotFound)),
            "alert not xml" => (file, Answer("oops")),
            "alert without details" => (file, Answer("""<cap:alert xmlns:cap="urn:oasis:names:tc:emergency:cap:1.2"/>""")),
            "alert with bad date" => (file, Answer((broken with { Expires = "tomorrow" }).ToXml())),
            "alert with a date without offset" => (file, Answer((broken with { Onset = "2026-12-24T12:00:00" }).ToXml())),
            "alert with bad polygon" => (file, Answer((broken with { Areas = "<cap:area><cap:areaDesc>?</cap:areaDesc><cap:polygon>-18,x</cap:polygon></cap:area>" }).ToXml())),
            "alert with a DTD" => (file, Answer(broken.ToXml().Replace("<cap:alert ", "<!DOCTYPE a [<!ENTITY b \"c\">]><cap:alert ", StringComparison.Ordinal))),
            "alert with unknown status" => (file, Answer((broken with { Status = "Real" }).ToXml())),
            "alert with unknown scope" => (file, Answer((broken with { Scope = "Everyone" }).ToXml())),
            "alert with unknown type" => (file, Answer((broken with { Type = "Warning" }).ToXml())),
            _ => throw new ArgumentOutOfRangeException(nameof(failure)),
        };
        if (change.Url == file)
        {
            api.AlertFeeds.Alerts.Add(broken);
        }

        api.AlertFeeds.Overrides[change.Url] = change.Respond;
    }

    private static async Task AssertUnavailableAsync(ApiFactory api, string url)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(response.Headers.RetryAfter?.Delta);
    }

    private static async Task<List<JsonElement>> GetAlertsAsync(ApiFactory api, string url) =>
        [.. (await GetOkAsync(api, url)).GetProperty("alerts").EnumerateArray()];

    private static async Task<JsonElement> GetOkAsync(ApiFactory api, string url)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }
}
