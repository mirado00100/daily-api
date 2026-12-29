using static DailyApi.Tests.ApiCalls;

namespace DailyApi.Tests;

public sealed class DocumentationTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OpenApi_DescribesTheRatesEndpointAndItsOutcomes()
    {
        await using var api = new ApiFactory();

        var operation = await GetDocumentationAsync(api, "/v1/currency/rates");

        Assert.False(string.IsNullOrWhiteSpace(operation.GetProperty("summary").GetString()));
        Assert.Equal(["base", "quotes"], operation.GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("name").GetString()));
        Assert.All(operation.GetProperty("parameters").EnumerateArray(), p => Assert.True(p.TryGetProperty("description", out _)));
        Assert.Equal(["200", "400", "429", "503"], operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task OpenApi_ListsOnlyTheEssentialEndpoints()
    {
        await using var api = new ApiFactory();

        var paths = (await GetOkAsync(api, "/openapi/v1.json")).GetProperty("paths").EnumerateObject();

        Assert.Equal(
            ["/v1/currency/rates", "/v1/weather", "/v1/weather/places"],
            paths.Select(path => path.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Docs_ShowsThePageToTryTheApi()
    {
        await using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/docs", Token);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }
}
