using Microsoft.Extensions.Options;

namespace DailyApi.Currency;

/// <summary>Keeps the last known rates, and asks the source again only when they are due.</summary>
internal sealed partial class CurrencyRateCache(
    ICurrencySource source,
    TimeProvider time,
    IOptions<CurrencyOptions> options,
    ILogger<CurrencyRateCache> logger)
{
    private readonly Lock _starting = new();
    private volatile State _state = new(null, DateTimeOffset.MinValue, NextAttempt: DateTimeOffset.MinValue);
    private Task _refresh = Task.CompletedTask;

    /// <returns>The rates, or <c>null</c> when the source has failed and none were ever received.</returns>
    public async Task<CachedRates?> GetAsync(CancellationToken cancellationToken)
    {
        if (IsRefreshDue())
        {
            // With rates already in hand, a slow source is not worth a long wait.
            var wait = _state.Table is null ? Timeout.InfiniteTimeSpan : options.Value.RefreshWait;
            try
            {
                await StartOrJoinRefresh().WaitAsync(wait, cancellationToken);
            }
            catch (TimeoutException)
            {
                // The refresh goes on in the background. Answer with the last known rates.
            }
        }

        var state = _state;
        return state.Table is null
            ? null
            : new CachedRates(state.Table, state.RetrievedAt, IsStale: time.GetUtcNow() >= state.RetrievedAt + options.Value.CacheDuration);
    }

    private bool IsRefreshDue() => time.GetUtcNow() >= _state.NextAttempt;

    private Task StartOrJoinRefresh()
    {
        lock (_starting)
        {
            if (_refresh.IsCompleted && IsRefreshDue())
            {
                // Shared by all waiting requests, so no single request may cancel it. The source's timeout limits it.
                _refresh = Task.Run(() => RefreshAsync(CancellationToken.None), CancellationToken.None);
            }

            return _refresh;
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var table = await source.GetRatesAsync(cancellationToken);
            var now = time.GetUtcNow();
            _state = new State(table, now, NextAttempt: now + options.Value.CacheDuration);
        }
        catch (CurrencySourceException exception)
        {
            LogSourceFailed(exception, options.Value.RetryDelay);
            _state = _state with { NextAttempt = time.GetUtcNow() + options.Value.RetryDelay };
        }
    }

    [LoggerMessage(LogLevel.Warning, "Currency source failed, next attempt in {RetryDelay}")]
    private partial void LogSourceFailed(Exception exception, TimeSpan retryDelay);

    private sealed record State(RateTable? Table, DateTimeOffset RetrievedAt, DateTimeOffset NextAttempt);
}
