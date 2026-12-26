using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Services.Abstractions.StartupApps;

public interface IAppWindowPlacer
{
    IReadOnlyList<AppWindow> GetAppWindows();

    WindowObservation? Observe(nint hwnd);

    int GetDesktopCount();

    PlacementApplyResult Apply(nint hwnd, WindowObservation current, WindowPlacement target);
}
