using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Abstractions;

/// <summary>User settings that can be changed from the UI.</summary>
public interface IUserSettings
{
    string FontFamilyName { get; set; }
    double FontSize { get; set; }
    bool IsCalendarExpanded { get; set; }
    WeatherSettings Weather { get; set; }
    void Save();
}
