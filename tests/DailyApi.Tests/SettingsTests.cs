using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace DailyApi.Tests;

/// <summary>A bad setting must stop the API at startup, not surprise its callers later.</summary>
public sealed class SettingsTests
{
    [Theory]
    [InlineData("Currency:CacheDuration", "00:00:00")]
    [InlineData("Currency:RetryDelay", "1.00:00:01")]
    [InlineData("Currency:Timeout", "00:00:00")]
    [InlineData("Currency:RefreshWait", "00:01:01")]
    [InlineData("Weather:CacheDuration", "1.00:00:01")]
    [InlineData("Weather:MaxStaleAge", "00:00:00")]
    [InlineData("Weather:MaxCachedPlaces", "0")]
    [InlineData("Weather:PlacesCacheDuration", "30.00:00:01")]
    [InlineData("Weather:PlacesMaxStaleAge", "00:00:00")]
    [InlineData("Weather:MaxCachedSearches", "100001")]
    [InlineData("Weather:AlertsCacheDuration", "01:00:01")]
    [InlineData("Weather:AlertsMaxStaleAge", "06:00:01")]
    [InlineData("Weather:RetryDelay", "00:00:00")]
    [InlineData("Weather:MaxSourceRequestsPerMinute", "0")]
    [InlineData("Weather:MaxSourceRequestsPerHour", "0")]
    [InlineData("Weather:MaxSourceRequestsPerDay", "1000001")]
    [InlineData("Weather:Timeout", "00:01:01")]
    [InlineData("Weather:RefreshWait", "00:00:00")]
    public async Task Startup_WithASettingOutOfRange_FailsNamingIt(string key, string value)
    {
        await using var api = new ApiFactory((key, value));
        using var logs = new RecordedLogs();
        await using var logged = api.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

        // The test host may dispose the API before reading its error, so only the log always tells the cause.
        Assert.ThrowsAny<Exception>(() => logged.CreateClient());

        Assert.Contains(logs.Lines, line => line.Contains($"OptionsValidationException: {key.Split(':')[1]}:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Currency:CacheDuration", "1.00:00:00")]
    [InlineData("Currency:Timeout", "00:00:00.001")]
    [InlineData("Weather:PlacesMaxStaleAge", "30.00:00:00")]
    [InlineData("Weather:AlertsCacheDuration", "00:00:01")]
    public async Task Startup_WithASettingAtItsLimit_Succeeds(string key, string value)
    {
        await using var api = new ApiFactory((key, value));

        using var client = api.CreateClient();
    }
}
