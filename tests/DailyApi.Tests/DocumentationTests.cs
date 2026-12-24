using System.Net.Http.Json;
using System.Text.Json;

namespace DailyApi.Tests;

public sealed class DocumentationTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Criterion 6.

    [Fact]
    public async Task OpenApi_DescribesTheRatesEndpointAndItsOutcomes()
    {
        await using var api = new ApiFactory();
        using var client = api.CreateClient();

        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Token);

        var operation = document.GetProperty("paths").GetProperty("/v1/currency/rates").GetProperty("get");
        Assert.False(string.IsNullOrWhiteSpace(operation.GetProperty("summary").GetString()));
        Assert.Equal(["base", "quotes"], operation.GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("name").GetString()));
        Assert.All(operation.GetProperty("parameters").EnumerateArray(), p => Assert.True(p.TryGetProperty("description", out _)));
        Assert.Equal(["200", "400", "429", "503"], operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).Order(StringComparer.Ordinal));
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
