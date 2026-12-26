using DeskSteward.Models.Screens;

namespace DeskSteward.Services.Abstractions.Screens;

public interface IDisplayInfo
{
    IReadOnlyList<MonitorInfo> GetMonitors(bool includeDevicePath = false);
}
