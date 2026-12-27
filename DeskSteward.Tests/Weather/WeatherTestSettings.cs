using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.Tests.Weather;

internal sealed class WeatherTestSettings : IUserSettings
{
    public string FontFamilyName { get; set; } = "Consolas";

    public double FontSize { get; set; } = 12;

    public bool IsCalendarExpanded { get; set; }

    public WeatherSettings Weather { get; set; } = WeatherSettings.Default;

    public int SaveCount { get; private set; }

    public void Save() => SaveCount++;
}
