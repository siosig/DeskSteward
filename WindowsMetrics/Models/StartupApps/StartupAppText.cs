using System.Globalization;
using System.Text;
using WindowsMetrics.Models.Localization;

namespace WindowsMetrics.Models.StartupApps;

public static class StartupAppText
{
    private static readonly CompositeFormat PlacementDesktopFormat = CompositeFormat.Parse(UiStrings.Placement_Desktop);

    public static string ForState(StartupAppState state) => state switch
    {
        StartupAppState.NotRun => "—",
        StartupAppState.Waiting => UiStrings.StartupState_Waiting,
        StartupAppState.Launched => UiStrings.StartupState_Launched,
        StartupAppState.AlreadyRunning => UiStrings.StartupState_AlreadyRunning,
        StartupAppState.Placed => UiStrings.StartupState_Placed,
        StartupAppState.PlacedWithoutDesktop => UiStrings.StartupState_PlacedWithoutDesktop,
        StartupAppState.FileNotFound => UiStrings.StartupState_FileNotFound,
        StartupAppState.ElevationRequired => UiStrings.StartupState_ElevationRequired,
        StartupAppState.LaunchFailed => UiStrings.StartupState_LaunchFailed,
        StartupAppState.WindowNotFound => UiStrings.StartupState_WindowNotFound,
        StartupAppState.AccessDenied => UiStrings.StartupState_AccessDenied,
        StartupAppState.NotKept => UiStrings.StartupState_NotKept,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    public static bool IsFailure(StartupAppState state) => state is
        StartupAppState.PlacedWithoutDesktop
        or StartupAppState.FileNotFound
        or StartupAppState.ElevationRequired
        or StartupAppState.LaunchFailed
        or StartupAppState.WindowNotFound
        or StartupAppState.AccessDenied
        or StartupAppState.NotKept;

    public static string ForPlacement(WindowPlacement? placement)
    {
        if (placement is null)
        {
            return UiStrings.Placement_NotSaved;
        }

        string desktop = placement.Desktop == 0
            ? UiStrings.Placement_NoDesktop
            : string.Format(CultureInfo.InvariantCulture, PlacementDesktopFormat, placement.Desktop);
        string state = placement.State switch
        {
            WindowShowState.Maximized => UiStrings.Placement_Maximized,
            WindowShowState.Minimized => UiStrings.Placement_Minimized,
            _ => UiStrings.Placement_Normal,
        };
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{desktop} / ({placement.X}, {placement.Y}) / {placement.Width}×{placement.Height} / {state}");
    }

    public static string ForCaptureError(PlacementCaptureError error) => error switch
    {
        PlacementCaptureError.NotRunning => UiStrings.Capture_NotRunning,
        PlacementCaptureError.WindowNotFound => UiStrings.Capture_WindowNotFound,
        PlacementCaptureError.ReadFailed => UiStrings.Capture_ReadFailed,
        _ => throw new ArgumentOutOfRangeException(nameof(error), error, null),
    };
}
