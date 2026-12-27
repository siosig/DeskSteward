using System.Globalization;
using DeskSteward.Models.Weather;
using DeskSteward.Tests.Support.Features;
using DeskSteward.ViewModels;

namespace DeskSteward.Tests.ViewModels;

public sealed class WeatherViewModelTests
{
    private static readonly DateTimeOffset FetchedAt = new(2026, 1, 2, 3, 4, 0, TimeSpan.Zero);

    private static readonly WeatherRegion Region = new("Shibuya", "Tokyo", new GeoPoint(35.66, 139.7));

    private readonly FakeWeatherMonitor _monitor = new();

    private WeatherViewModel CreateViewModel() => new(_monitor, new InlineUiDispatcher());

    private static WeatherState Reading(
        WeatherCondition condition = WeatherCondition.Clear, bool isDay = true, double temperature = 20) =>
        WeatherState.Available(new WeatherReading(Region, condition, isDay, temperature, FetchedAt));

    [Fact]
    public void Disabled_HidesTheSection()
    {
        var viewModel = CreateViewModel();

        Assert.False(viewModel.IsVisible);
        Assert.False(viewModel.HasReading);
        Assert.False(viewModel.HasMessage);
    }

    [Fact]
    public void Available_ShowsTheReading()
    {
        _monitor.Current = Reading(temperature: 21.36);

        var viewModel = CreateViewModel();

        Assert.True(viewModel.IsVisible);
        Assert.True(viewModel.HasReading);
        Assert.False(viewModel.HasMessage);
        Assert.Equal("晴れ", viewModel.ConditionText);
        Assert.Equal("21.4°C", viewModel.TemperatureText);
        Assert.Equal("Shibuya", viewModel.RegionText);
    }

    [Theory]
    [InlineData(-0.04, "0.0°C")]
    [InlineData(-12.25, "-12.3°C")]
    [InlineData(12.25, "12.3°C")]
    [InlineData(0, "0.0°C")]
    public void Temperature_IsRoundedAwayFromZero(double temperature, string expected)
    {
        _monitor.Current = Reading(temperature: temperature);

        Assert.Equal(expected, CreateViewModel().TemperatureText);
    }

    [Theory]
    [InlineData(WeatherCondition.Clear, true, "\u2600", "晴れ")]
    [InlineData(WeatherCondition.Clear, false, "\U0001F319", "晴れ")]
    [InlineData(WeatherCondition.PartlyCloudy, true, "\u26C5", "晴れ時々曇り")]
    [InlineData(WeatherCondition.Cloudy, true, "\u2601", "曇り")]
    [InlineData(WeatherCondition.Fog, true, "\U0001F32B", "霧")]
    [InlineData(WeatherCondition.Drizzle, true, "\U0001F326", "霧雨")]
    [InlineData(WeatherCondition.Rain, true, "\U0001F327", "雨")]
    [InlineData(WeatherCondition.Snow, true, "\u2744", "雪")]
    [InlineData(WeatherCondition.Thunderstorm, true, "\u26C8", "雷雨")]
    [InlineData(WeatherCondition.Unknown, true, "?", "不明")]
    public void Condition_HasGlyphAndText(WeatherCondition condition, bool isDay, string glyph, string text)
    {
        _monitor.Current = Reading(condition, isDay);

        var viewModel = CreateViewModel();

        Assert.Equal(glyph, viewModel.Glyph);
        Assert.Equal(text, viewModel.ConditionText);
    }

    [Fact]
    public void ReadingTooltip_HasDisplayTextAndLocalUpdateTime()
    {
        _monitor.Current = Reading();
        var time = FetchedAt.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

        Assert.Equal($"Shibuya (Tokyo)\n更新: {time}", CreateViewModel().ReadingTooltip);
    }

    [Fact]
    public void Loading_ShowsTheMessage()
    {
        _monitor.Current = WeatherState.Loading;

        var viewModel = CreateViewModel();

        Assert.True(viewModel.IsVisible);
        Assert.False(viewModel.HasReading);
        Assert.True(viewModel.HasMessage);
        Assert.False(viewModel.IsLocationDenied);
        Assert.Equal("天気を取得中…", viewModel.Message);
    }

    [Theory]
    [InlineData(WeatherFailure.ServiceUnavailable, "天気を取得できません", false)]
    [InlineData(WeatherFailure.LocationUnavailable, "現在地を特定できません。⚙ の「天気」で地域を指定できます", false)]
    [InlineData(
        WeatherFailure.LocationDenied,
        "位置情報が許可されていません。Windows の設定で許可するか、⚙ の「天気」で地域を指定してください",
        true)]
    public void Unavailable_ShowsTheReason(WeatherFailure failure, string message, bool denied)
    {
        _monitor.Current = WeatherState.Unavailable(failure);

        var viewModel = CreateViewModel();

        Assert.True(viewModel.IsVisible);
        Assert.False(viewModel.HasReading);
        Assert.True(viewModel.HasMessage);
        Assert.Equal(message, viewModel.Message);
        Assert.Equal(denied, viewModel.IsLocationDenied);
    }

    [Fact]
    public void Changed_UpdatesTheDisplay()
    {
        var viewModel = CreateViewModel();

        _monitor.Publish(Reading());

        Assert.True(viewModel.IsVisible);
        Assert.True(viewModel.HasReading);

        _monitor.Publish(WeatherState.Unavailable(WeatherFailure.LocationDenied));

        Assert.False(viewModel.HasReading);
        Assert.True(viewModel.IsLocationDenied);
        Assert.Equal(string.Empty, viewModel.TemperatureText);
        Assert.Equal(string.Empty, viewModel.ReadingTooltip);

        _monitor.Publish(WeatherState.Disabled);

        Assert.False(viewModel.IsVisible);
        Assert.False(viewModel.IsLocationDenied);
        Assert.Equal(string.Empty, viewModel.Message);
    }
}
