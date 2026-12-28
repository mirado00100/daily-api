using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

internal sealed class AlertCache(
    IAlertSource source,
    TimeProvider time,
    IOptions<WeatherOptions> options,
    ILogger<AlertCache> logger)
    : SourceCache<AlertCache.AllAlerts, IReadOnlyList<MappedAlert>>(
        "Alert",
        new CacheRules(options.Value.AlertsCacheDuration, options.Value.AlertsMaxStaleAge, MaxItems: 1),
        options.Value,
        quota: null,
        time,
        logger)
{
    public Task<SourceLookup<IReadOnlyList<MappedAlert>>> GetAsync(CancellationToken cancellationToken) =>
        GetAsync(default, cancellationToken);

    protected override Task<IReadOnlyList<MappedAlert>> FetchAsync(AllAlerts key, CancellationToken cancellationToken) =>
        source.GetAlertsAsync(cancellationToken);

    /// <summary>The only key: one source, read whole.</summary>
    internal readonly record struct AllAlerts;
}
