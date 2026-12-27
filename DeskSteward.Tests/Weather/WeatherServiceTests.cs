using System.Net;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Abstractions.Weather;
using DeskSteward.Services.Weather;
using DeskSteward.Tests.Support.Features;
using Microsoft.Extensions.Logging.Abstractions;

namespace DeskSteward.Tests.Weather;

public class WeatherServiceTests
{
    private const string Forecast = """{"current":{"temperature_2m":12.5,"weather_code":0,"is_day":1}}""";
    private const string Name = """{"city":"Tokyo"}""";

    private readonly WeatherTestHttp _http = new(Forecast, Name);
    private readonly FakeLocationProvider _locations = new();
    private readonly ManualTimeProvider _time = new();
    private readonly WeatherTestSettings _settings = new();
    private int _changes;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private WeatherService Create(bool enabled = true)
    {
        _settings.Weather = new WeatherSettings(enabled, null);
        var service = new WeatherService(
            _settings, _http.CreateFetcher(_locations, _time), _time, NullLogger<WeatherService>.Instance);
        service.Changed += () => _changes++;
        return service;
    }

    [Fact]
    public async Task Disabled_DoesNothing()
    {
        var service = Create(enabled: false);

        await service.TickAsync(Token);

        Assert.Equal(WeatherStatus.Disabled, service.Current.Status);
        Assert.Equal(0, _locations.CallCount);
        Assert.Equal(0, _http.ForecastCount + _http.NameCount);
    }

    [Fact]
    public async Task Enabled_PublishesLoadingThenAvailable()
    {
        var service = Create();
        var seen = new List<WeatherStatus>();
        service.Changed += () => seen.Add(service.Current.Status);

        await service.TickAsync(Token);

        Assert.Equal([WeatherStatus.Loading, WeatherStatus.Available], seen);
    }

    [Fact]
    public async Task Refetches_OnlyAfterTheUpdateInterval()
    {
        var service = Create();
        await service.TickAsync(Token);

        _time.Advance(TimeSpan.FromMinutes(9));
        await service.TickAsync(Token);
        Assert.Equal(1, _http.ForecastCount);

        _time.Advance(TimeSpan.FromMinutes(1));
        await service.TickAsync(Token);
        Assert.Equal(2, _http.ForecastCount);
    }

    [Fact]
    public async Task RequestRefresh_FetchesAtOnce()
    {
        var service = Create();
        await service.TickAsync(Token);

        service.RequestRefresh();
        await service.TickAsync(Token);

        Assert.Equal(2, _http.ForecastCount);
    }

    [Fact]
    public async Task RegionChange_GoesThroughLoading()
    {
        var service = Create();
        await service.TickAsync(Token);
        var seen = new List<WeatherStatus>();
        service.Changed += () => seen.Add(service.Current.Status);

        _settings.Weather = new WeatherSettings(true, new WeatherRegion("Osaka", "", new GeoPoint(34.69, 135.5)));
        await service.TickAsync(Token);

        Assert.Equal([WeatherStatus.Loading, WeatherStatus.Available], seen);
        Assert.Equal("Osaka", service.Current.Reading!.Region.Name);
    }

    [Fact]
    public async Task UnchangedState_DoesNotRaiseChanged()
    {
        var service = Create(enabled: false);

        await service.TickAsync(Token);
        await service.TickAsync(Token);

        Assert.Equal(0, _changes);
    }

    [Fact]
    public async Task Failures_RetryWithBackoffCappedAtTheUpdateInterval()
    {
        _http.ForecastStatus = HttpStatusCode.InternalServerError;
        var service = Create();
        await service.TickAsync(Token);
        var expected = 1;

        foreach (int minutes in (int[])[1, 2, 4, 8, 10, 10])
        {
            _time.Advance(TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1));
            await service.TickAsync(Token);
            Assert.Equal(expected, _http.ForecastCount);

            _time.Advance(TimeSpan.FromSeconds(1));
            await service.TickAsync(Token);
            Assert.Equal(++expected, _http.ForecastCount);
        }
    }

    [Fact]
    public async Task LocationDenied_DropsTheValueAndRetriesAfterOneMinute()
    {
        var service = Create();
        await service.TickAsync(Token);
        _locations.Result = new LocationResult(LocationStatus.Denied, null);

        _time.Advance(WeatherService.UpdateInterval);
        await service.TickAsync(Token);
        Assert.Equal(WeatherState.Unavailable(WeatherFailure.LocationDenied), service.Current);

        _time.Advance(TimeSpan.FromSeconds(59));
        await service.TickAsync(Token);
        Assert.Equal(2, _locations.CallCount);

        _time.Advance(TimeSpan.FromSeconds(1));
        await service.TickAsync(Token);
        Assert.Equal(3, _locations.CallCount);
        Assert.Null(service.Current.Reading);
    }

    [Fact]
    public async Task Failure_KeepsTheDisplayWhileTheValueRemains()
    {
        var service = Create();
        await service.TickAsync(Token);
        var shown = service.Current;
        var changes = _changes;
        _http.ForecastStatus = HttpStatusCode.InternalServerError;

        _time.Advance(WeatherService.UpdateInterval);
        await service.TickAsync(Token);

        Assert.Equal(2, _http.ForecastCount);
        Assert.Equal(shown, service.Current);
        Assert.Equal(changes, _changes);
    }

    [Fact]
    public async Task Value_ExpiresExactlyOneHourAfterSuccess()
    {
        var service = Create();
        await service.TickAsync(Token);
        _http.ForecastStatus = HttpStatusCode.InternalServerError;

        _time.Advance(WeatherService.MaximumAge - TimeSpan.FromSeconds(1));
        await service.TickAsync(Token);
        Assert.Equal(WeatherStatus.Available, service.Current.Status);

        _time.Advance(TimeSpan.FromSeconds(1));
        await service.TickAsync(Token);
        Assert.Equal(WeatherState.Unavailable(WeatherFailure.ServiceUnavailable), service.Current);
    }

    [Fact]
    public async Task ClockSetBack_DropsTheValueAndFetches()
    {
        var service = Create();
        await service.TickAsync(Token);
        _http.ForecastStatus = HttpStatusCode.InternalServerError;

        _time.Advance(TimeSpan.FromMinutes(-5));
        await service.TickAsync(Token);

        Assert.Equal(2, _http.ForecastCount);
        Assert.Equal(WeatherState.Unavailable(WeatherFailure.ServiceUnavailable), service.Current);
    }

    [Fact]
    public async Task UnexpectedError_IsReportedAsUnavailableAndRecovers()
    {
        _http.ForecastException = new InvalidOperationException("boom");
        var service = Create();

        await service.TickAsync(Token);
        Assert.Equal(WeatherState.Unavailable(WeatherFailure.ServiceUnavailable), service.Current);

        _http.ForecastException = null;
        _time.Advance(TimeSpan.FromMinutes(1));
        await service.TickAsync(Token);
        Assert.Equal(WeatherStatus.Available, service.Current.Status);
    }

    [Fact]
    public async Task Disabling_CancelsTheFetchInProgress()
    {
        var locations = new HangingLocationProvider();
        _settings.Weather = new WeatherSettings(true, null);
        using var service = new WeatherService(
            _settings, _http.CreateFetcher(locations, _time), _time, NullLogger<WeatherService>.Instance);
        var disabled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.Changed += () =>
        {
            if (service.Current.Status == WeatherStatus.Disabled)
            {
                disabled.TrySetResult();
            }
        };
        var limit = TimeSpan.FromSeconds(10);

        await service.StartAsync(Token);
        await locations.Started.Task.WaitAsync(limit, Token);
        _settings.Weather = new WeatherSettings(false, null);
        service.RequestRefresh();
        await locations.Canceled.Task.WaitAsync(limit, Token);
        await disabled.Task.WaitAsync(limit, Token);
        await service.StopAsync(Token);

        Assert.Equal(WeatherStatus.Disabled, service.Current.Status);
        Assert.Equal(0, _http.ForecastCount + _http.NameCount);
    }

    private sealed class HangingLocationProvider : ILocationProvider
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Canceled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<LocationResult> GetCurrentAsync(CancellationToken cancellationToken)
        {
            var never = new TaskCompletionSource<LocationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = cancellationToken.Register(() =>
            {
                Canceled.TrySetResult();
                never.TrySetCanceled(cancellationToken);
            });
            Started.TrySetResult();
            return await never.Task;
        }
    }
}
