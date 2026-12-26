namespace WindowsMetrics.Models.StartupApps;

// Window lists are handled in Z order from the top.
public sealed record AppWindow(nint Hwnd, string ExeFileName, bool HasFrame);

// A Desktop of 0 means the number is unknown.
public sealed record WindowObservation(Rectangle Bounds, WindowShowState State, int Desktop, bool IsOnAllDesktops);

public enum PlacementApplyResult
{
    Requested,
    DesktopMoveFailed,
    AccessDenied,
    WindowGone,
}
