using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Abstractions.Weather;

/// <summary>Publishes the current weather. Changed is raised on an arbitrary thread.</summary>
public interface IWeatherMonitor
{
    WeatherState Current { get; }

    event Action? Changed;

    /// <summary>Rereads the settings and fetches now instead of at the next scheduled time.</summary>
    void RequestRefresh();
}
