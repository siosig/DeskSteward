using System.Net.Http;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DeskSteward.Models.Localization;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Abstractions.Weather;
using DeskSteward.Services.Weather;

namespace DeskSteward.ViewModels.Settings;

/// <summary>The Weather tab. Nothing is saved until the settings are applied.</summary>
public sealed partial class WeatherPageViewModel(
    IUserSettings settings, IWeatherMonitor monitor, IRegionSearch regions) : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial bool IsEnabled { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<WeatherRegion> Candidates { get; private set; } = [];

    [ObservableProperty]
    public partial WeatherRegion? SelectedCandidate { get; set; }

    /// <summary>Null means the Windows location.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RegionText))]
    [NotifyCanExecuteChangedFor(nameof(UseWindowsLocationCommand))]
    public partial WeatherRegion? Region { get; private set; }

    public string RegionText => Region?.DisplayText ?? UiStrings.Weather_AutomaticRegion;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    public void Load()
    {
        var current = settings.Weather;
        IsEnabled = current.IsEnabled;
        Region = current.Region;
        Candidates = [];
        SelectedCandidate = null;
        Message = string.Empty;
    }

    public void Apply()
    {
        var next = new WeatherSettings(IsEnabled, Region);
        if (next != settings.Weather)
        {
            settings.Weather = next;
            settings.Save();
            monitor.RequestRefresh();
        }
        else if (monitor.Current.Status == WeatherStatus.Unavailable)
        {
            // Retry at once after the user has fixed an OS setting.
            monitor.RequestRefresh();
        }
    }

    partial void OnSelectedCandidateChanged(WeatherRegion? value)
    {
        if (value is not null)
        {
            Region = value;
        }
    }

    private bool CanSearch => IsEnabled && !string.IsNullOrWhiteSpace(SearchText);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private async Task SearchAsync(CancellationToken cancellationToken)
    {
        Candidates = [];
        Message = string.Empty;
        try
        {
            var found = await regions.SearchAsync(SearchText, cancellationToken);
            Candidates = found;
            if (found.Count == 0)
            {
                Message = UiStrings.Weather_NoCandidates;
            }
        }
        catch (Exception error) when (error is HttpRequestException or JsonException
            or WeatherDataException or OperationCanceledException)
        {
            Message = UiStrings.Weather_SearchFailed;
        }
    }

    private bool CanUseWindowsLocation => Region is not null;

    [RelayCommand(CanExecute = nameof(CanUseWindowsLocation))]
    private void UseWindowsLocation()
    {
        SelectedCandidate = null;
        Region = null;
    }
}
