using System.Net;
using System.Net.Http;
using System.Text;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions.Weather;
using DeskSteward.Services.Weather;
using DeskSteward.Tests.Support.Features;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace DeskSteward.Tests.Weather;

public class WeatherFetcherTests
{
    private const string Forecast = """{"current":{"temperature_2m":12.5,"weather_code":0,"is_day":1}}""";
    private const string Name = """{"city":"Tokyo","countryName":"Japan"}""";

    private readonly WeatherTestHttp _http = new(Forecast, Name);
    private readonly FakeLocationProvider _locations = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private WeatherFetcher Create() => _http.CreateFetcher(_locations, TimeProvider.System);

    [Fact]
    public async Task ManualRegion_SkipsLocationAndReverseGeocoding()
    {
        var region = new WeatherRegion("Osaka", "", new GeoPoint(34.69, 135.5));

        var result = await Create().FetchAsync(region, Token);

        Assert.Same(region, result.Reading!.Region);
        Assert.Equal(0, _locations.CallCount);
        Assert.Equal(1, _http.ForecastCount);
        Assert.Equal(0, _http.NameCount);
    }

    [Fact]
    public async Task FoundLocation_RequestsWeatherAndName()
    {
        var result = await Create().FetchAsync(null, Token);

        Assert.Equal("Tokyo", result.Reading!.Region.Name);
        Assert.Equal(12.5, result.Reading.TemperatureCelsius);
        Assert.Contains("latitude=35.69&longitude=139.69", _http.LastForecast!.Query);
    }

    [Theory]
    [InlineData(LocationStatus.Denied, WeatherFailure.LocationDenied)]
    [InlineData(LocationStatus.Unavailable, WeatherFailure.LocationUnavailable)]
    public async Task NoLocation_FailsWithoutHttp(LocationStatus status, WeatherFailure expected)
    {
        _locations.Result = new LocationResult(status, null);

        var result = await Create().FetchAsync(null, Token);

        Assert.Equal(expected, result.Failure);
        Assert.Null(result.Reading);
        Assert.Equal(0, _http.ForecastCount + _http.NameCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, Forecast)]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.OK, """{"current":{}}""")]
    public async Task BadForecast_IsServiceUnavailable(HttpStatusCode status, string body)
    {
        _http.ForecastStatus = status;
        _http.ForecastBody = body;

        var result = await Create().FetchAsync(null, Token);

        Assert.Equal(WeatherFailure.ServiceUnavailable, result.Failure);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task ForecastTimeout_IsServiceUnavailable()
    {
        _http.ForecastException = new TaskCanceledException();

        var result = await Create().FetchAsync(null, Token);

        Assert.Equal(WeatherFailure.ServiceUnavailable, result.Failure);
    }

    [Fact]
    public async Task NameFailure_ShowsCoordinatesAndRetriesNextTime()
    {
        _http.NameStatus = HttpStatusCode.InternalServerError;
        var fetcher = Create();

        var first = await fetcher.FetchAsync(null, Token);
        _http.NameStatus = HttpStatusCode.OK;
        var second = await fetcher.FetchAsync(null, Token);

        Assert.Equal("35.69, 139.69", first.Reading!.Region.Name);
        Assert.Equal("Tokyo", second.Reading!.Region.Name);
        Assert.Equal(2, _http.NameCount);
    }

    [Fact]
    public async Task SamePosition_AsksForTheNameOnce()
    {
        var fetcher = Create();

        await fetcher.FetchAsync(null, Token);
        await fetcher.FetchAsync(null, Token);

        Assert.Equal(1, _http.NameCount);
        Assert.Equal(2, _http.ForecastCount);
    }

    [Fact]
    public async Task CallerCancellation_Propagates()
    {
        _http.ForecastException = new TaskCanceledException();
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create().FetchAsync(null, cancel.Token));
    }
}
