using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

/// <summary>Decides when the source may be asked: within its quota, and not while it is failing. See docs/adr/0005.</summary>
internal sealed partial class SourceGate(TimeProvider time, IOptions<WeatherOptions> options, ILogger<SourceGate> logger)
{
    private readonly (int Limit, TimeSpan Period)[] _limits =
    [
        (options.Value.MaxSourceRequestsPerMinute, TimeSpan.FromMinutes(1)),
        (options.Value.MaxSourceRequestsPerHour, TimeSpan.FromHours(1)),
        (options.Value.MaxSourceRequestsPerDay, TimeSpan.FromDays(1)),
    ];

    private readonly Lock _deciding = new();
    private readonly List<DateTimeOffset> _requests = [];
    private DateTimeOffset _pausedUntil = DateTimeOffset.MinValue;
    private DateTimeOffset _limitLoggedUntil = DateTimeOffset.MinValue;

    /// <summary>Counts a request if one is allowed now.</summary>
    /// <returns><c>null</c> when allowed, or else when to try again.</returns>
    public DateTimeOffset? TryEnter()
    {
        lock (_deciding)
        {
            var now = time.GetUtcNow();
            if (_pausedUntil > now)
            {
                return _pausedUntil;
            }

            _requests.RemoveAll(request => request <= now - TimeSpan.FromDays(1));
            var allowedAt = _limits.Max(limit => FindWhenAllowed(limit.Limit, limit.Period));
            if (allowedAt > now)
            {
                if (now >= _limitLoggedUntil)
                {
                    LogLimitReached(allowedAt);
                    _limitLoggedUntil = allowedAt;
                }

                return allowedAt;
            }

            _requests.Add(now);
            return null;
        }
    }

    /// <summary>Leaves the source alone for a while, whatever the place.</summary>
    public void Pause()
    {
        lock (_deciding)
        {
            _pausedUntil = time.GetUtcNow() + options.Value.RetryDelay;
        }
    }

    /// <summary>A full period is free again when the oldest of its last requests leaves it.</summary>
    private DateTimeOffset FindWhenAllowed(int limit, TimeSpan period) =>
        _requests.Count < limit ? DateTimeOffset.MinValue : _requests[^limit] + period;

    [LoggerMessage(LogLevel.Warning, "Weather source request limit reached, next request at {AllowedAt}")]
    private partial void LogLimitReached(DateTimeOffset allowedAt);
}
