using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DailyApi.Tests;

/// <summary>What the API needs to run behind a proxy that handles HTTPS.</summary>
public sealed class DeploymentTests
{
    private const string PrivateProxy = "10.0.1.5";
    private const string RatesRoute = "/v1/currency/rates";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_WhenTheSourceWasNeverAsked_Returns200WithoutARedirect()
    {
        await using var api = new ApiFactory();
        using var client = api.CreateClient(new() { AllowAutoRedirect = false });

        using var response = await client.GetAsync("/health", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Health_IsNotRateLimited()
    {
        await using var api = new ApiFactory(("RateLimit:RequestsPerMinute", "1"));
        using var client = api.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            using var response = await client.GetAsync("/health", Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Theory]
    [InlineData(PrivateProxy, "https")]
    [InlineData("172.18.0.2", "https")]
    [InlineData("192.168.1.2", "https")]
    [InlineData("::ffff:10.0.1.5", "https")]
    [InlineData("fd00::2", "https")]
    [InlineData("203.0.113.7", "http")]
    public async Task ForwardedScheme_IsUsedOnlyFromAPrivateNetwork(string sender, string expectedScheme)
    {
        await using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var response = await SendAsync(client, "/openapi/v1.json", sender, "198.51.100.1");

        var document = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        var server = new Uri(document.GetProperty("servers")[0].GetProperty("url").GetString()!);
        Assert.Equal(expectedScheme, server.Scheme);
    }

    [Theory]
    // Each visitor behind the proxy has their own limit.
    [InlineData(PrivateProxy, "198.51.100.1", "198.51.100.2", HttpStatusCode.OK)]
    [InlineData(PrivateProxy, "198.51.100.1", "198.51.100.1", HttpStatusCode.TooManyRequests)]
    // Only the last address is the proxy's own. A visitor can invent the ones before it.
    [InlineData(PrivateProxy, "192.0.2.8, 198.51.100.1", "192.0.2.9, 198.51.100.1", HttpStatusCode.TooManyRequests)]
    // Without a proxy, a visitor can't change address by sending the header.
    [InlineData("203.0.113.7", "198.51.100.1", "198.51.100.2", HttpStatusCode.TooManyRequests)]
    public async Task RateLimit_CountsTheVisitorAndNotTheProxy(string sender, string first, string second, HttpStatusCode expected)
    {
        await using var api = new ApiFactory(("RateLimit:RequestsPerMinute", "1"));
        using var client = api.CreateClient();

        using var allowed = await SendAsync(client, RatesRoute, sender, first);
        using var response = await SendAsync(client, RatesRoute, sender, second);

        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string route, string sender, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Headers.Add(ApiFactory.ClientIpHeader, sender);
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", "https");
        return await client.SendAsync(request, Token);
    }
}
