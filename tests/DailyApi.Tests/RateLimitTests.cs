using System.Net;

namespace DailyApi.Tests;

public sealed class RateLimitTests
{
    private const string Route = "/v1/currency/rates";

    // Criterion 5.

    [Fact]
    public async Task Get_WhenOneAddressExceedsTheLimit_Returns429ForThatAddressOnly()
    {
        await using var api = new ApiFactory(("RateLimit:RequestsPerMinute", "2"));
        using var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, "192.0.2.1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, "192.0.2.1")).StatusCode);
        using var refused = await SendAsync(client, "192.0.2.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(refused.Headers.RetryAfter);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, "192.0.2.2")).StatusCode);
    }

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", HttpStatusCode.TooManyRequests)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", HttpStatusCode.OK)]
    [InlineData("192.0.2.1", "::ffff:192.0.2.1", HttpStatusCode.TooManyRequests)]
    [InlineData("::ffff:192.0.2.1", "::ffff:192.0.2.2", HttpStatusCode.OK)]
    public async Task Get_FromTwoAddresses_SharesTheLimitWithinOneNetwork(string first, string second, HttpStatusCode expected)
    {
        await using var api = new ApiFactory(("RateLimit:RequestsPerMinute", "1"));
        using var client = api.CreateClient();

        using var allowed = await SendAsync(client, first);
        using var response = await SendAsync(client, second);

        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Route);
        request.Headers.Add(ApiFactory.ClientIpHeader, address);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
