using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

/// <summary>Keeps the last known weather of each recently used place, and asks the source again only when it is due.</summary>
internal sealed partial class WeatherCache(
    IWeatherSource source,
    SourceGate gate,
    TimeProvider time,
    IOptions<WeatherOptions> options,
    ILogger<WeatherCache> logger)
{
    private readonly Lock _usingPlaces = new();
    private readonly RecentPlaces<Place> _known = new(options.Value.MaxCachedPlaces);

    // Apart from the known ones, so that lookups that fail or are still waiting can't push out known weather.
    private readonly RecentPlaces<Place> _unknown = new(options.Value.MaxCachedPlaces);

    public async Task<WeatherLookup> GetAsync(Coordinates coordinates, CancellationToken cancellationToken)
    {
        var place = Use(coordinates);
        if (IsRefreshDue(place))
        {
            // With usable weather already in hand, a slow source is not worth a long wait.
            var wait = ReadUsable(place) is null ? Timeout.InfiniteTimeSpan : options.Value.RefreshWait;
            try
            {
                await StartOrJoinRefresh(place).WaitAsync(wait, cancellationToken);
            }
            catch (TimeoutException)
            {
                // The refresh goes on in the background. Answer with the last known weather.
            }
        }

        return new WeatherLookup(ReadUsable(place), RetryAfter: place.State.NextAttempt - time.GetUtcNow());
    }

    private Place Use(Coordinates coordinates)
    {
        lock (_usingPlaces)
        {
            if ((_known.Use(coordinates) ?? _unknown.Use(coordinates)) is { } found)
            {
                return found;
            }

            var place = new Place(coordinates);
            _unknown.Add(coordinates, place);
            return place;
        }
    }

    private void MarkAsKnown(Place place)
    {
        lock (_usingPlaces)
        {
            _unknown.Remove(place.Coordinates);
            if (_known.Use(place.Coordinates) is null)
            {
                _known.Add(place.Coordinates, place);
            }
        }
    }

    private CachedWeather? ReadUsable(Place place)
    {
        var state = place.State;
        var age = time.GetUtcNow() - state.RetrievedAt;
        return state.Forecast is null || (age >= options.Value.CacheDuration && age > options.Value.MaxStaleAge)
            ? null
            : new CachedWeather(state.Forecast, state.RetrievedAt, IsStale: age >= options.Value.CacheDuration);
    }

    private bool IsRefreshDue(Place place) => time.GetUtcNow() >= place.State.NextAttempt;

    private Task StartOrJoinRefresh(Place place)
    {
        lock (place.Starting)
        {
            if (place.Refresh.IsCompleted && IsRefreshDue(place))
            {
                // Shared by all waiting requests, so no single request may cancel it. The source's timeout limits it.
                place.Refresh = Task.Run(() => RefreshAsync(place, CancellationToken.None), CancellationToken.None);
            }

            return place.Refresh;
        }
    }

    private async Task RefreshAsync(Place place, CancellationToken cancellationToken)
    {
        if (gate.TryEnter() is { } allowedAt)
        {
            place.State = place.State with { NextAttempt = allowedAt };
            return;
        }

        try
        {
            var forecast = await source.GetForecastAsync(place.Coordinates, cancellationToken);
            var now = time.GetUtcNow();
            place.State = new State(forecast, now, NextAttempt: now + options.Value.CacheDuration);
            MarkAsKnown(place);
        }
        catch (WeatherSourceException exception)
        {
            if (exception.AffectsAllPlaces)
            {
                gate.Pause();
            }

            LogSourceFailed(exception, options.Value.RetryDelay);
            place.State = place.State with { NextAttempt = time.GetUtcNow() + options.Value.RetryDelay };
        }
    }

    // No coordinates here: they can tell where a visitor is.
    [LoggerMessage(LogLevel.Warning, "Weather source failed for a place, next attempt in {RetryDelay}")]
    private partial void LogSourceFailed(Exception exception, TimeSpan retryDelay);

    private sealed class Place(Coordinates coordinates)
    {
        private volatile State _state = new(null, DateTimeOffset.MinValue, NextAttempt: DateTimeOffset.MinValue);

        public Coordinates Coordinates { get; } = coordinates;

        public Lock Starting { get; } = new();

        public Task Refresh { get; set; } = Task.CompletedTask;

        public State State
        {
            get => _state;
            set => _state = value;
        }
    }

    private sealed record State(WeatherForecast? Forecast, DateTimeOffset RetrievedAt, DateTimeOffset NextAttempt);
}
