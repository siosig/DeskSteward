namespace DeskSteward.Models.Weather;

/// <summary>Why the weather cannot be shown.</summary>
public enum WeatherFailure
{
    None,
    LocationDenied,
    LocationUnavailable,
    ServiceUnavailable,
}
