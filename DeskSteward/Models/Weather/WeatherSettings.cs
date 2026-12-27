namespace DeskSteward.Models.Weather;

/// <summary>User settings of the weather display. A null region means the Windows location.</summary>
public sealed record WeatherSettings(bool IsEnabled, WeatherRegion? Region)
{
    /// <summary>Disabled, following the Windows location.</summary>
    public static WeatherSettings Default { get; } = new(IsEnabled: false, Region: null);
}
