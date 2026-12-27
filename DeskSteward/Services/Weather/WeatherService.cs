using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Abstractions.Weather;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DeskSteward.Services.Weather;

/// <summary>Keeps the current weather up to date while the weather display is enabled.</summary>
public sealed partial class WeatherService(
    IUserSettings settings, WeatherFetcher fetcher, TimeProvider timeProvider, ILogger<WeatherService> logger)
    : BackgroundService, IWeatherMonitor
{
    internal static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(15);
    internal static readonly TimeSpan UpdateInterval = TimeSpan.FromMinutes(10);
    internal static readonly TimeSpan DeniedRetryInterval = TimeSpan.FromMinutes(1);
    internal static readonly TimeSpan MaximumAge = TimeSpan.FromHours(1);

    private readonly Lock _gate = new();
    private CancellationTokenSource? _tick;
    private int _refreshRequested;
    private volatile WeatherState _current = WeatherState.Disabled;

    // Touched only by the loop.
    private WeatherSettings? _applied;
    private WeatherReading? _reading;
    private DateTimeOffset? _nextAt;
    private DateTimeOffset? _lastAttemptAt;
    private int _failureCount;
    private WeatherFailure _lastFailure;
    private WeatherFailure _loggedFailure;

    public WeatherState Current => _current;

    public event Action? Changed;

    public void RequestRefresh()
    {
        Interlocked.Exchange(ref _refreshRequested, 1);
        CancellationTokenSource? tick;
        lock (_gate)
        {
            tick = _tick;
        }

        try
        {
            tick?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // That tick has ended; the next one reads the flag and the settings.
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using var tick = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            lock (_gate)
            {
                _tick = tick;
            }

            try
            {
                await TickAsync(tick.Token).ConfigureAwait(false);
                var delay = settings.Weather.IsEnabled ? TickInterval : Timeout.InfiniteTimeSpan;
                await Task.Delay(delay, timeProvider, tick.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // A refresh request or shutdown; the loop condition tells them apart.
            }
            finally
            {
                lock (_gate)
                {
                    _tick = null;
                }
            }
        }
    }

    internal async Task TickAsync(CancellationToken cancellationToken)
    {
        bool refresh = Interlocked.Exchange(ref _refreshRequested, 0) == 1;
        var weather = settings.Weather;
        if (!weather.IsEnabled)
        {
            Reset();
            _applied = null;
            Publish(WeatherState.Disabled);
            return;
        }

        if (weather != _applied)
        {
            Reset();
            _applied = weather;
            Publish(WeatherState.Loading);
        }

        var now = timeProvider.GetUtcNow();
        ExpireReading(now);
        if (!(refresh || _nextAt is null || now >= _nextAt || now < _lastAttemptAt))
        {
            return;
        }

        _lastAttemptAt = now;
        _nextAt = null; // a canceled fetch stays due
        var result = await FetchAsync(weather.Region, cancellationToken).ConfigureAwait(false);
        Apply(result);
    }

    private async Task<WeatherFetchResult> FetchAsync(WeatherRegion? region, CancellationToken cancellationToken)
    {
        try
        {
            return await fetcher.FetchAsync(region, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            // An exception escaping a BackgroundService would stop the whole host.
            LogUnexpected(error);
            return new WeatherFetchResult(null, WeatherFailure.ServiceUnavailable, error);
        }
    }

    private void Apply(WeatherFetchResult result)
    {
        var now = timeProvider.GetUtcNow();
        if (result.Reading is { } reading)
        {
            if (_loggedFailure != WeatherFailure.None)
            {
                LogRecovered();
            }

            _reading = reading;
            _failureCount = 0;
            _lastFailure = WeatherFailure.None;
            _loggedFailure = WeatherFailure.None;
            _nextAt = now + UpdateInterval;
            Publish(WeatherState.Available(reading));
            return;
        }

        _failureCount++;
        _lastFailure = result.Failure;
        if (result.Failure != _loggedFailure)
        {
            _loggedFailure = result.Failure;
            LogFailed(result.Failure, result.Error?.GetType().Name ?? "none");
        }

        if (result.Failure == WeatherFailure.LocationDenied)
        {
            _reading = null;
            _nextAt = now + DeniedRetryInterval;
            Publish(WeatherState.Unavailable(result.Failure));
            return;
        }

        _nextAt = now + TimeSpan.FromMinutes(Math.Min(Math.Pow(2, _failureCount - 1), UpdateInterval.TotalMinutes));
        ExpireReading(now);
        if (_reading is null)
        {
            Publish(WeatherState.Unavailable(result.Failure));
        }
    }

    private void ExpireReading(DateTimeOffset now)
    {
        if (_reading is null)
        {
            return;
        }

        var age = now - _reading.FetchedAt;
        if (age >= TimeSpan.Zero && age < MaximumAge)
        {
            return;
        }

        _reading = null;
        if (_current.Status == WeatherStatus.Available)
        {
            var failure = _lastFailure == WeatherFailure.None ? WeatherFailure.ServiceUnavailable : _lastFailure;
            Publish(WeatherState.Unavailable(failure));
        }
    }

    private void Reset()
    {
        _reading = null;
        _nextAt = null;
        _lastAttemptAt = null;
        _failureCount = 0;
        _lastFailure = WeatherFailure.None;
        _loggedFailure = WeatherFailure.None;
    }

    private void Publish(WeatherState state)
    {
        if (state == _current)
        {
            return;
        }

        _current = state;
        Changed?.Invoke();
    }

    [LoggerMessage(LogLevel.Warning, "Weather update failed: {Failure} ({ErrorType})")]
    private partial void LogFailed(WeatherFailure failure, string errorType);

    [LoggerMessage(LogLevel.Information, "Weather update recovered")]
    private partial void LogRecovered();

    [LoggerMessage(LogLevel.Error, "Weather update failed unexpectedly")]
    private partial void LogUnexpected(Exception error);
}
