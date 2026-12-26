using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface IWindowCommands
{
    CommandError? MinimizeActiveWindow();

    CommandError? MaximizeActiveWindow();

    CommandError? CloseActiveWindow();

    CommandError? ShowDesktop();

    CommandError? ToggleAlwaysOnTop();

    CommandError? SetOpacity(int opacity);

    CommandError? CenterWindow();

    CommandError? SwitchToNextWindow();

    CommandError? AdjustForegroundOpacityBy(int delta);

    CommandError? MaximizeAll();

    CommandError? SnapToRegion(ScreenEdge region);
}
