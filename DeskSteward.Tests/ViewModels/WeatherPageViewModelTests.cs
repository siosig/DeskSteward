using System.Net.Http;
using DeskSteward.Models.Localization;
using DeskSteward.Models.Weather;
using DeskSteward.Tests.Support.Features;
using DeskSteward.Tests.Weather;
using DeskSteward.ViewModels.Settings;

namespace DeskSteward.Tests.ViewModels;

public sealed class WeatherPageViewModelTests
{
    private static readonly WeatherRegion Osaka = new("Osaka", "Japan", new GeoPoint(34.69, 135.5));

    private readonly WeatherTestSettings _settings = new();
    private readonly FakeWeatherMonitor _monitor = new();
    private readonly FakeRegionSearch _search = new();

    private WeatherPageViewModel Create(bool enabled = true, WeatherRegion? region = null)
    {
        _settings.Weather = new WeatherSettings(enabled, region);
        var viewModel = new WeatherPageViewModel(_settings, _monitor, _search);
        viewModel.Load();
        return viewModel;
    }

    [Fact]
    public void Load_CopiesSettingsAndClearsResults()
    {
        var viewModel = Create(region: Osaka);

        Assert.True(viewModel.IsEnabled);
        Assert.Equal("Osaka (Japan)", viewModel.RegionText);
        Assert.Empty(viewModel.Candidates);
        Assert.Empty(viewModel.Message);
    }

    [Theory]
    [InlineData(false, "Osaka")]
    [InlineData(true, " ")]
    public void Search_IsDisabled(bool enabled, string text)
    {
        var viewModel = Create(enabled);
        viewModel.SearchText = text;

        Assert.False(viewModel.SearchCommand.CanExecute(null));
    }

    [Fact]
    public async Task Search_NoResults_ShowsMessage()
    {
        var viewModel = Create();
        viewModel.SearchText = "x";

        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Equal(UiStrings.Weather_NoCandidates, viewModel.Message);
    }

    [Fact]
    public async Task Search_Failure_ShowsMessage()
    {
        _search.Failure = new HttpRequestException("boom");
        var viewModel = Create();
        viewModel.SearchText = "Osaka";

        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Equal(UiStrings.Weather_SearchFailed, viewModel.Message);
    }

    [Fact]
    public async Task SelectingACandidate_SetsTheRegion_AndWindowsLocationClearsIt()
    {
        _search.Results = [Osaka];
        var viewModel = Create();
        viewModel.SearchText = "Osaka";
        await viewModel.SearchCommand.ExecuteAsync(null);

        viewModel.SelectedCandidate = viewModel.Candidates[0];
        Assert.Equal(Osaka, viewModel.Region);
        Assert.True(viewModel.UseWindowsLocationCommand.CanExecute(null));

        viewModel.UseWindowsLocationCommand.Execute(null);
        Assert.Null(viewModel.Region);
        Assert.Equal(UiStrings.Weather_AutomaticRegion, viewModel.RegionText);
    }

    [Fact]
    public void Apply_Changed_SavesAndRefreshes()
    {
        var viewModel = Create(enabled: false);
        viewModel.IsEnabled = true;

        viewModel.Apply();

        Assert.True(_settings.Weather.IsEnabled);
        Assert.Equal(1, _settings.SaveCount);
        Assert.Equal(1, _monitor.RefreshCount);
    }

    [Theory]
    [InlineData(WeatherStatus.Unavailable, 1)]
    [InlineData(WeatherStatus.Disabled, 0)]
    public void Apply_Unchanged_RefreshesOnlyWhenUnavailable(WeatherStatus status, int refreshes)
    {
        _monitor.Current = status == WeatherStatus.Unavailable
            ? WeatherState.Unavailable(WeatherFailure.ServiceUnavailable)
            : WeatherState.Disabled;
        var viewModel = Create();

        viewModel.Apply();

        Assert.Equal(0, _settings.SaveCount);
        Assert.Equal(refreshes, _monitor.RefreshCount);
    }
}
