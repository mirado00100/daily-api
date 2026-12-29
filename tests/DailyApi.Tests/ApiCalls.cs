using System.Net;
using System.Text.Json;

namespace DailyApi.Tests;

/// <summary>Requests to the API, with the checks that every endpoint shares.</summary>
internal static class ApiCalls
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<JsonElement> GetOkAsync(ApiFactory api, string url)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    /// <returns>What the documentation says of a route.</returns>
    public static async Task<JsonElement> GetDocumentationAsync(ApiFactory api, string route) =>
        (await GetOkAsync(api, "/openapi/v1.json")).GetProperty("paths").GetProperty(route).GetProperty("get");

    /// <returns>What the response says is wrong with the parameter.</returns>
    public static async Task<string> AssertBadRequestAsync(ApiFactory api, string url, string parameter)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        var problem = body.GetProperty("errors").GetProperty(parameter)[0].GetString();
        Assert.False(string.IsNullOrWhiteSpace(problem));
        return problem;
    }

    /// <returns>How long the response asks to wait.</returns>
    public static async Task<TimeSpan> AssertUnavailableAsync(ApiFactory api, string url)
    {
        using var client = api.CreateClient();
        using var response = await client.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(response.Headers.RetryAfter?.Delta);
        return response.Headers.RetryAfter.Delta.Value;
    }
}
