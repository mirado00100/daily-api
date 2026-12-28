namespace DailyApi.Weather;

/// <summary>
/// Keeps the last known data of each recently used key, and asks the source again only when it is due.
/// After the source fails, leaves it alone for a while, whatever the key.
/// </summary>
internal abstract partial class SourceCache<TKey, T>(
    string sourceName,
    CacheRules rules,
    WeatherOptions options,
    SourceQuota? quota,
    TimeProvider time,
    ILogger logger)
    where TKey : struct, IEquatable<TKey>
    where T : class
{
    private readonly Lock _usingEntries = new();
    private readonly RecentItems<TKey, Entry> _known = new(rules.MaxItems);

    // Apart from the known ones, so that lookups that fail or are still waiting can't push out known data.
    private readonly RecentItems<TKey, Entry> _unknown = new(rules.MaxItems);

    private readonly Lock _pausing = new();
    private DateTimeOffset _pausedUntil = DateTimeOffset.MinValue;

    public async Task<SourceLookup<T>> GetAsync(TKey key, CancellationToken cancellationToken)
    {
        var entry = Use(key);
        if (IsRefreshDue(entry))
        {
            // With usable data already in hand, a slow source is not worth a long wait.
            var wait = ReadUsable(entry) is null ? Timeout.InfiniteTimeSpan : options.RefreshWait;
            try
            {
                await StartOrJoinRefresh(entry).WaitAsync(wait, cancellationToken);
            }
            catch (TimeoutException)
            {
                // The refresh goes on in the background. Answer with the last known data.
            }
        }

        return new SourceLookup<T>(ReadUsable(entry), RetryAfter: entry.State.NextAttempt - time.GetUtcNow());
    }

    /// <exception cref="WeatherSourceException">The source is down, too slow, or sent unusable data.</exception>
    protected abstract Task<T> FetchAsync(TKey key, CancellationToken cancellationToken);

    private Entry Use(TKey key)
    {
        lock (_usingEntries)
        {
            if ((_known.Use(key) ?? _unknown.Use(key)) is { } found)
            {
                return found;
            }

            var entry = new Entry(key);
            _unknown.Add(key, entry);
            return entry;
        }
    }

    private void MarkAsKnown(Entry entry)
    {
        lock (_usingEntries)
        {
            _unknown.Remove(entry.Key);
            if (_known.Use(entry.Key) is null)
            {
                _known.Add(entry.Key, entry);
            }
        }
    }

    private CachedData<T>? ReadUsable(Entry entry)
    {
        var state = entry.State;
        var age = time.GetUtcNow() - state.RetrievedAt;
        var isStale = age >= rules.Duration;
        return state.Value is null || (isStale && age > rules.MaxStaleAge)
            ? null
            : new CachedData<T>(state.Value, state.RetrievedAt, isStale);
    }

    private bool IsRefreshDue(Entry entry) => time.GetUtcNow() >= entry.State.NextAttempt;

    private Task StartOrJoinRefresh(Entry entry)
    {
        lock (entry.Starting)
        {
            if (entry.Refresh.IsCompleted && IsRefreshDue(entry))
            {
                // Shared by all waiting requests, so no single request may cancel it. The source's timeout limits it.
                entry.Refresh = Task.Run(() => RefreshAsync(entry, CancellationToken.None), CancellationToken.None);
            }

            return entry.Refresh;
        }
    }

    private async Task RefreshAsync(Entry entry, CancellationToken cancellationToken)
    {
        if ((FindPauseEnd() ?? quota?.TryTake()) is { } allowedAt)
        {
            entry.State = entry.State with { NextAttempt = allowedAt };
            return;
        }

        try
        {
            var value = await FetchAsync(entry.Key, cancellationToken);
            var now = time.GetUtcNow();
            entry.State = new State(value, now, NextAttempt: now + rules.Duration);
            MarkAsKnown(entry);
        }
        catch (WeatherSourceException exception)
        {
            if (exception.Failure == SourceFailure.QuotaExceeded && quota is not null)
            {
                quota.Pause();
            }
            else if (exception.Failure != SourceFailure.ThisRequest)
            {
                Pause();
            }

            LogSourceFailed(exception, sourceName, options.RetryDelay);
            entry.State = entry.State with { NextAttempt = time.GetUtcNow() + options.RetryDelay };
        }
    }

    private DateTimeOffset? FindPauseEnd()
    {
        lock (_pausing)
        {
            return _pausedUntil > time.GetUtcNow() ? _pausedUntil : null;
        }
    }

    private void Pause()
    {
        lock (_pausing)
        {
            _pausedUntil = time.GetUtcNow() + options.RetryDelay;
        }
    }

    // No key here: it can tell where a person is.
    [LoggerMessage(LogLevel.Warning, "{Source} source failed, next attempt in {RetryDelay}")]
    private partial void LogSourceFailed(Exception exception, string source, TimeSpan retryDelay);

    private sealed class Entry(TKey key)
    {
        private volatile State _state = new(null, DateTimeOffset.MinValue, NextAttempt: DateTimeOffset.MinValue);

        public TKey Key { get; } = key;

        public Lock Starting { get; } = new();

        public Task Refresh { get; set; } = Task.CompletedTask;

        public State State
        {
            get => _state;
            set => _state = value;
        }
    }

    private sealed record State(T? Value, DateTimeOffset RetrievedAt, DateTimeOffset NextAttempt);
}
