using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DailyApi.Tests.Currency;

public sealed class CurrencyRatesTests
{
    private const string Route = "/v1/currency/rates";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Criterion 1: rates, their date and the source.

    [Fact]
    public async Task GetRates_WithoutParameters_ReturnsAriaryForOneEuro()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, Route);

        Assert.Equal("EUR", body.GetProperty("base").GetString());
        var rate = Assert.Single(body.GetProperty("rates").EnumerateArray());
        Assert.Equal("MGA", rate.GetProperty("quote").GetString());
        Assert.Equal(5000m, rate.GetProperty("rate").GetDecimal());
        Assert.Equal("2026-12-24", rate.GetProperty("date").GetString());
        Assert.Equal("Frankfurter", body.GetProperty("source").GetProperty("name").GetString());
        Assert.Equal("https://frankfurter.dev", body.GetProperty("source").GetProperty("url").GetString());
        Assert.Equal(api.Clock.GetUtcNow(), body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.False(body.GetProperty("stale").GetBoolean());
        Assert.Equal("https://api.frankfurter.dev/v2/rates?base=EUR", api.Frankfurter.LastUri?.ToString());
    }

    [Theory]
    [InlineData("USD", "MGA", "4000", "2026-12-23")]
    [InlineData("USD", "EUR", "0.8", "2026-12-23")]
    [InlineData("MGA", "GBP", "0.00016", "2026-12-24")]
    [InlineData("GBP", "USD", "1.5625", "2026-12-23")]
    [InlineData("EUR", "EUR", "1", "2026-12-24")]
    public async Task GetRates_ForAnyPair_ConvertsAndKeepsTheOlderDate(string from, string to, string rate, string date)
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, $"{Route}?base={from}&quotes={to}");

        var result = Assert.Single(body.GetProperty("rates").EnumerateArray());
        Assert.Equal(decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture), result.GetProperty("rate").GetDecimal());
        Assert.Equal(date, result.GetProperty("date").GetString());
    }

    [Fact]
    public async Task GetRates_WhenDivisionIsEndless_RoundsToSixSignificantDigits()
    {
        await using var api = new ApiFactory();
        api.Frankfurter.Respond = _ => FakeFrankfurter.Json("""
            [{"date":"2026-12-24","base":"EUR","quote":"MGA","rate":4941.01},
             {"date":"2026-12-24","base":"EUR","quote":"USD","rate":1.0683}]
            """);

        var body = await GetOkAsync(api, $"{Route}?base=MGA&quotes=EUR,USD");

        Assert.Equal([0.000202388m, 0.000216211m], body.GetProperty("rates").EnumerateArray().Select(r => r.GetProperty("rate").GetDecimal()));
    }

    // Criterion 2: codes.

    [Fact]
    public async Task GetRates_WithLowercaseSpacesAndDuplicates_ReturnsEachCurrencyOnce()
    {
        await using var api = new ApiFactory();

        var body = await GetOkAsync(api, $"{Route}?base=usd&quotes=mga,%20gbp,MGA");

        Assert.Equal("USD", body.GetProperty("base").GetString());
        Assert.Equal(["MGA", "GBP"], body.GetProperty("rates").EnumerateArray().Select(r => r.GetProperty("quote").GetString()));
    }

    [Theory]
    [InlineData("base=EURO", "base", "EURO")]
    [InlineData("base=E1R", "base", "E1R")]
    [InlineData("quotes=MGA,U$", "quotes", "U$")]
    [InlineData("quotes=,", "quotes", "at least one")]
    [InlineData("base=ZZZ", "base", "ZZZ")]
    [InlineData("quotes=MGA,ZZZ", "quotes", "ZZZ")]
    public async Task GetRates_WithBadCode_Returns400NamingTheProblem(string query, string parameter, string mention)
    {
        await using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var response = await client.GetAsync($"{Route}?{query}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Contains(mention, body.GetProperty("errors").GetProperty(parameter)[0].GetString(), StringComparison.Ordinal);
    }

    // Criterion 3: cache.

    [Fact]
    public async Task GetRates_WithinAnHour_CallsTheSourceOnceForAllPairs()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromMinutes(59));
        await GetOkAsync(api, $"{Route}?base=USD&quotes=GBP");

        Assert.Equal(1, api.Frankfurter.Calls);
    }

    [Fact]
    public async Task GetRates_AfterAnHour_CallsTheSourceAgain()
    {
        await using var api = new ApiFactory();

        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromHours(1));
        var body = await GetOkAsync(api, Route);

        Assert.Equal(2, api.Frankfurter.Calls);
        Assert.Equal(api.Clock.GetUtcNow(), body.GetProperty("retrievedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task GetRates_WithSimultaneousRequests_CallsTheSourceOnce()
    {
        await using var api = new ApiFactory();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.Frankfurter.Respond = async _ =>
        {
            await release.Task;
            return await FakeFrankfurter.Json(FakeFrankfurter.Rates);
        };

        var requests = Enumerable.Range(0, 10).Select(_ => GetOkAsync(api, Route)).ToList();
        release.SetResult();
        await Task.WhenAll(requests);

        Assert.Equal(1, api.Frankfurter.Calls);
    }

    // Criterion 4: the source is down, slow or sends nonsense.

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetRates_WhenSourceFailsWithoutKnownRates_Returns503(string failure)
    {
        await using var api = new ApiFactory(("Currency:Timeout", "00:00:01"));
        api.Frankfurter.Respond = FailureNamed(failure);
        using var client = api.CreateClient();

        using var response = await client.GetAsync(Route, Token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetRates_WhenSourceFailsAfterSuccess_ReturnsLastRatesAsStale(string failure)
    {
        await using var api = new ApiFactory(("Currency:Timeout", "00:00:01"));
        var firstRetrieval = api.Clock.GetUtcNow();
        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromHours(2));
        api.Frankfurter.Respond = FailureNamed(failure);

        var body = await GetOkAsync(api, Route);

        Assert.True(body.GetProperty("stale").GetBoolean());
        Assert.Equal(firstRetrieval, body.GetProperty("retrievedAt").GetDateTimeOffset());
        Assert.Equal(5000m, body.GetProperty("rates")[0].GetProperty("rate").GetDecimal());
    }

    [Fact]
    public async Task GetRates_AfterAFailure_WaitsBeforeTryingAgainThenRecovers()
    {
        await using var api = new ApiFactory();
        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromHours(2));
        api.Frankfurter.Respond = FailureNamed("down");

        await GetOkAsync(api, Route);
        await GetOkAsync(api, Route);
        Assert.Equal(2, api.Frankfurter.Calls);

        api.Frankfurter.Respond = _ => FakeFrankfurter.Json(FakeFrankfurter.Rates);
        api.Clock.Advance(TimeSpan.FromMinutes(1));
        var body = await GetOkAsync(api, Route);

        Assert.False(body.GetProperty("stale").GetBoolean());
        Assert.Equal(3, api.Frankfurter.Calls);
    }

    [Fact]
    public async Task GetRates_WhenClientGivesUp_FinishesTheSameCallForTheNextOne()
    {
        await using var api = new ApiFactory();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.Frankfurter.Respond = async token =>
        {
            await release.Task.WaitAsync(token);
            return await FakeFrankfurter.Json(FakeFrankfurter.Rates);
        };
        using var client = api.CreateClient();
        using var impatience = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync(Route, impatience.Token));
        var next = GetOkAsync(api, Route);
        release.SetResult();
        await next;

        Assert.Equal(1, api.Frankfurter.Calls);
    }

    [Fact]
    public async Task GetRates_WhenSourceIsSlowAndRatesAreKnown_AnswersWithoutWaitingForIt()
    {
        await using var api = new ApiFactory(("Currency:Timeout", "00:01:00"), ("Currency:RefreshWait", "00:00:00.100"));
        await GetOkAsync(api, Route);
        api.Clock.Advance(TimeSpan.FromHours(2));
        api.Frankfurter.Respond = FailureNamed("slow");

        var body = await GetOkAsync(api, Route).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.True(body.GetProperty("stale").GetBoolean());
    }

    [Fact]
    public async Task GetRates_WhenSomeRowsAreUnusable_KeepsTheOthers()
    {
        await using var api = new ApiFactory();
        api.Frankfurter.Respond = _ => FakeFrankfurter.Json("""
            [null, {}, {"date":"2026-12-24","quote":"ABC","rate":0},
             {"date":"2026-12-24","quote":"MGA","rate":5000},
             {"date":"2026-12-24","quote":"MGA","rate":1}]
            """);

        var body = await GetOkAsync(api, Route);

        Assert.Equal(5000m, body.GetProperty("rates")[0].GetProperty("rate").GetDecimal());
    }

    public static TheoryData<string> Failures => ["down", "error", "slow", "not json", "empty", "null", "missing fields", "zero rate", "unknown charset"];

    private static Func<CancellationToken, Task<HttpResponseMessage>> FailureNamed(string name) => name switch
    {
        "down" => _ => throw new HttpRequestException("connection refused"),
        "error" => _ => FakeFrankfurter.Json("{}", HttpStatusCode.InternalServerError),
        "slow" => async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        }
        ,
        "not json" => _ => FakeFrankfurter.Json("<html>"),
        "empty" => _ => FakeFrankfurter.Json("[]"),
        "null" => _ => FakeFrankfurter.Json("[null]"),
        "missing fields" => _ => FakeFrankfurter.Json("[{}]"),
        "zero rate" => _ => FakeFrankfurter.Json("""[{"date":"2026-12-24","base":"EUR","quote":"MGA","rate":0}]"""),
        "unknown charset" => async _ =>
        {
            var response = await FakeFrankfurter.Json(FakeFrankfurter.Rates);
            response.Content.Headers.ContentType = new("application/json") { CharSet = "bogus" };
            return response;
        }
        ,
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static async Task<JsonElement> GetOkAsync(ApiFactory api, string url)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }
}
