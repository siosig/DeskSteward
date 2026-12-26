using WindowsMetrics.Models.Screens;

namespace WindowsMetrics.Services.Abstractions.Screens;

public interface IDisplayInfo
{
    IReadOnlyList<MonitorInfo> GetMonitors(bool includeDevicePath = false);
}
