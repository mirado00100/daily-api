using System.ComponentModel.DataAnnotations;

namespace DailyApi.Weather;

internal sealed class WeatherOptions
{
    /// <summary>How long a place's weather is reused before asking the source again.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>How old the last known weather may be and still be returned when the source fails.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan MaxStaleAge { get; set; } = TimeSpan.FromHours(6);

    /// <summary>How many places to remember. When full, the least recently used one is dropped.</summary>
    [Range(1, 100_000)]
    public int MaxCachedPlaces { get; set; } = 1000;

    /// <summary>How long the places found by a search are reused before asking the source again.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "30.00:00:00")]
    public TimeSpan PlacesCacheDuration { get; set; } = TimeSpan.FromDays(1);

    /// <summary>How old the last known places may be and still be returned when the source fails.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "30.00:00:00")]
    public TimeSpan PlacesMaxStaleAge { get; set; } = TimeSpan.FromDays(7);

    /// <summary>How many place searches to remember. When full, the least recently used one is dropped.</summary>
    [Range(1, 100_000)]
    public int MaxCachedSearches { get; set; } = 1000;

    /// <summary>How long alerts are reused before reading the feeds again.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan AlertsCacheDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How old the last known alerts may be and still be returned when the source fails. Short, because "no alert" can become dangerous.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "06:00:00")]
    public TimeSpan AlertsMaxStaleAge { get; set; } = TimeSpan.FromHours(1);

    /// <summary>How long to leave the source alone after it fails, or one request alone when only its answer is unusable.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How many requests to send to Open-Meteo in any minute, for weather and places together. The reasons for the three limits are in docs/adr/0005.</summary>
    [Range(1, 1_000_000)]
    public int MaxSourceRequestsPerMinute { get; set; } = 200;

    /// <summary>The same, in any hour.</summary>
    [Range(1, 1_000_000)]
    public int MaxSourceRequestsPerHour { get; set; } = 1500;

    /// <summary>The same, in any 24 hours.</summary>
    [Range(1, 1_000_000)]
    public int MaxSourceRequestsPerDay { get; set; } = 3000;

    /// <summary>How long to wait for the source to answer. For alerts, this covers the English feed and all its files together.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "00:01:00")]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long a request waits for new data when it could answer with the last known one.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "00:01:00")]
    public TimeSpan RefreshWait { get; set; } = TimeSpan.FromSeconds(1);
}
