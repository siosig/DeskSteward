using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using DeskSteward.Models.Localization;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Abstractions.Weather;

namespace DeskSteward.ViewModels;

/// <summary>Turns the weather state into the text of the weather section.</summary>
public sealed partial class WeatherViewModel : ObservableObject
{
    public WeatherViewModel(IWeatherMonitor monitor, IUiDispatcher dispatcher)
    {
        // Read the latest state on the UI thread, so reordered notifications cannot restore an old one.
        monitor.Changed += () => _ = dispatcher.InvokeAsync(() => Apply(monitor.Current));
        Apply(monitor.Current);
    }

    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    [ObservableProperty]
    public partial bool HasReading { get; private set; }

    [ObservableProperty]
    public partial string Glyph { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ConditionText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string TemperatureText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string RegionText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ReadingTooltip { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasMessage { get; private set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLocationDenied { get; private set; }

    private void Apply(WeatherState state)
    {
        var reading = state.Reading;
        IsVisible = state.Status != WeatherStatus.Disabled;
        HasReading = reading is not null;
        Glyph = reading is null ? string.Empty : GlyphOf(reading.Condition, reading.IsDay);
        ConditionText = reading is null ? string.Empty : TextOf(reading.Condition);
        TemperatureText = reading is null ? string.Empty : FormatTemperature(reading.TemperatureCelsius);
        RegionText = reading?.Region.Name ?? string.Empty;
        ReadingTooltip = reading is null ? string.Empty : TooltipOf(reading);
        HasMessage = state.Status is WeatherStatus.Loading or WeatherStatus.Unavailable;
        Message = MessageOf(state);
        IsLocationDenied = state.Failure == WeatherFailure.LocationDenied;
    }

    private static string GlyphOf(WeatherCondition condition, bool isDay) => condition switch
    {
        WeatherCondition.Clear => isDay ? "\u2600" : "\U0001F319",
        WeatherCondition.PartlyCloudy => "\u26C5",
        WeatherCondition.Cloudy => "\u2601",
        WeatherCondition.Fog => "\U0001F32B",
        WeatherCondition.Drizzle => "\U0001F326",
        WeatherCondition.Rain => "\U0001F327",
        WeatherCondition.Snow => "\u2744",
        WeatherCondition.Thunderstorm => "\u26C8",
        _ => "?",
    };

    private static string TextOf(WeatherCondition condition) => condition switch
    {
        WeatherCondition.Clear => UiStrings.Weather_Clear,
        WeatherCondition.PartlyCloudy => UiStrings.Weather_PartlyCloudy,
        WeatherCondition.Cloudy => UiStrings.Weather_Cloudy,
        WeatherCondition.Fog => UiStrings.Weather_Fog,
        WeatherCondition.Drizzle => UiStrings.Weather_Drizzle,
        WeatherCondition.Rain => UiStrings.Weather_Rain,
        WeatherCondition.Snow => UiStrings.Weather_Snow,
        WeatherCondition.Thunderstorm => UiStrings.Weather_Thunderstorm,
        _ => UiStrings.Weather_Unknown,
    };

    private static string MessageOf(WeatherState state) => state.Status switch
    {
        WeatherStatus.Loading => UiStrings.Weather_Loading,
        WeatherStatus.Unavailable => state.Failure switch
        {
            WeatherFailure.LocationDenied => UiStrings.Weather_LocationDenied,
            WeatherFailure.LocationUnavailable => UiStrings.Weather_LocationUnavailable,
            _ => UiStrings.Weather_ServiceUnavailable,
        },
        _ => string.Empty,
    };

    private static string FormatTemperature(double celsius)
    {
        var rounded = Math.Round(celsius, 1, MidpointRounding.AwayFromZero);

        // Negative zero would be printed as "-0.0".
        var value = rounded == 0 ? 0 : rounded;
        return value.ToString("0.0", CultureInfo.InvariantCulture) + "°C";
    }

    private static string TooltipOf(WeatherReading reading)
    {
        var time = reading.FetchedAt.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        var updated = string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(UiStrings.Weather_UpdatedAt), time);
        return $"{reading.Region.DisplayText}\n{updated}";
    }
}
