namespace WindowsMetrics.Models.StartupApps;

public enum PlacementCaptureError
{
    None,
    NotRunning,
    WindowNotFound,
    ReadFailed,
}

public sealed record PlacementCapture(WindowPlacement? Placement, PlacementCaptureError Error);
