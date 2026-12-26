using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.Screens;
using WindowsMetrics.Services.Abstractions.StartupApps;
using WindowsMetrics.Services.Abstractions.Windows;

namespace WindowsMetrics.Infrastructure.StartupApps;

using Point = System.Drawing.Point;

/// <summary>Enumerates, observes and places startup app windows. Does not change the foreground or the currently shown virtual desktop.</summary>
public sealed class AppWindowPlacer(IWindowFinder windows, IDisplayInfo displays) : IAppWindowPlacer
{
    private const int ErrorAccessDenied = 5;
    private const int ErrorInvalidWindowHandle = 1400;

    public IReadOnlyList<AppWindow> GetAppWindows()
    {
        List<AppWindow> result = [];
        NativeMethods.EnumWindows(
            (hwnd, _) =>
            {
                if (TryDescribe(hwnd, out AppWindow? window))
                {
                    result.Add(window);
                }
                return true;
            },
            0);
        return result;
    }

    public WindowObservation? Observe(nint hwnd)
    {
        using var _ = DpiAwarenessScope.EnterPerMonitorV2();
        var placement = WINDOWPLACEMENT.Create();
        if (!NativeMethods.GetWindowPlacement(hwnd, ref placement))
        {
            return null;
        }

        WindowShowState state = placement.ShowCmd switch
        {
            NativeConstants.SW_SHOWMINIMIZED => WindowShowState.Minimized,
            NativeConstants.SW_SHOWMAXIMIZED => WindowShowState.Maximized,
            _ => WindowShowState.Normal,
        };

        Rectangle bounds;
        if (state == WindowShowState.Normal)
        {
            if (!NativeMethods.GetWindowRect(hwnd, out RECT rect))
            {
                return null;
            }
            bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        }
        else
        {
            // RcNormalPosition is in workspace coordinates, so convert it to screen coordinates.
            RECT normal = placement.RcNormalPosition;
            var workspace = Rectangle.FromLTRB(normal.Left, normal.Top, normal.Right, normal.Bottom);
            workspace.Offset(PlacementRules.WorkspaceOffset(workspace, displays.GetMonitors()));
            bounds = workspace;
        }

        int hr = VirtualDesktopNavigator.GetDesktopNumber(hwnd, out int number, out bool onAll);
        return new WindowObservation(bounds, state, hr >= 0 ? number : 0, hr >= 0 && onAll);
    }

    public int GetDesktopCount() => VirtualDesktopNavigator.GetCount(out int count) >= 0 ? count : 0;

    public PlacementApplyResult Apply(nint hwnd, WindowObservation current, WindowPlacement target)
    {
        using var _ = DpiAwarenessScope.EnterPerMonitorV2();
        if (!NativeMethods.IsWindow(hwnd))
        {
            return PlacementApplyResult.WindowGone;
        }

        bool desktopFailed = !PlacementRules.DesktopMatches(current, target) && VirtualDesktopNavigator.MoveTo(hwnd, target.Desktop) < 0;

        PlacementApplyResult result = PlacementRules.BoundsAndStateMatch(current, target)
            ? PlacementApplyResult.Requested
            : ApplyBounds(hwnd, current, target);

        // Lack of permission and a vanished window take precedence over a failed desktop move.
        return result == PlacementApplyResult.Requested && desktopFailed
            ? PlacementApplyResult.DesktopMoveFailed
            : result;
    }

    private bool TryDescribe(nint hwnd, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out AppWindow? window)
    {
        window = null;
        if (!NativeMethods.IsWindowVisible(hwnd)
            || NativeMethods.GetWindow(hwnd, NativeConstants.GW_OWNER) != 0
            || (NativeMethods.GetWindowLongPtrW(hwnd, NativeConstants.GWL_EXSTYLE) & NativeConstants.WS_EX_TOOLWINDOW) != 0
            || NativeMethods.GetWindowTextLengthW(hwnd) == 0
            || IsCloakedByApp(hwnd))
        {
            return false;
        }

        string name = windows.GetProcessNameByHwnd(hwnd);
        if (name.Length == 0)
        {
            return false;
        }

        int style = NativeMethods.GetWindowLongPtrW(hwnd, NativeConstants.GWL_STYLE);
        bool hasFrame = (style & NativeConstants.WS_CAPTION) == NativeConstants.WS_CAPTION
            || (style & NativeConstants.WS_THICKFRAME) != 0;
        window = new AppWindow(hwnd, name, hasFrame);
        return true;
    }

    // Windows cloaked by the shell (windows on another virtual desktop) remain targets.
    private static bool IsCloakedByApp(nint hwnd) =>
        NativeMethods.DwmGetWindowAttribute(hwnd, NativeConstants.DWMWA_CLOAKED, out int cloaked, sizeof(int)) >= 0
        && (cloaked & NativeConstants.DWM_CLOAKED_APP) != 0;

    private PlacementApplyResult ApplyBounds(nint hwnd, WindowObservation current, WindowPlacement target)
    {
        var placement = WINDOWPLACEMENT.Create();
        if (!NativeMethods.GetWindowPlacement(hwnd, ref placement))
        {
            return FromLastError();
        }

        Rectangle bounds = target.Bounds;
        Point offset = PlacementRules.WorkspaceOffset(bounds, displays.GetMonitors());
        placement.RcNormalPosition = new RECT
        {
            Left = bounds.Left - offset.X,
            Top = bounds.Top - offset.Y,
            Right = bounds.Right - offset.X,
            Bottom = bounds.Bottom - offset.Y,
        };
        placement.Flags = NativeConstants.WPF_ASYNCWINDOWPLACEMENT;

        switch (target.State)
        {
            case WindowShowState.Minimized:
                placement.ShowCmd = NativeConstants.SW_SHOWMINNOACTIVE;
                return NativeMethods.SetWindowPlacement(hwnd, placement) ? PlacementApplyResult.Requested : FromLastError();

            case WindowShowState.Maximized:
                // SW_SHOWMAXIMIZED steals the foreground, so go through minimized and restore to maximized with SW_SHOWNOACTIVATE.
                placement.ShowCmd = NativeConstants.SW_SHOWMINNOACTIVE;
                placement.Flags |= NativeConstants.WPF_RESTORETOMAXIMIZED;
                if (!NativeMethods.SetWindowPlacement(hwnd, placement))
                {
                    return FromLastError();
                }
                NativeMethods.ShowWindowAsync(hwnd, NativeConstants.SW_SHOWNOACTIVATE);
                return PlacementApplyResult.Requested;

            default:
                if (current.State != WindowShowState.Normal)
                {
                    placement.ShowCmd = NativeConstants.SW_SHOWNOACTIVATE;
                    if (!NativeMethods.SetWindowPlacement(hwnd, placement))
                    {
                        return FromLastError();
                    }
                }
                return NativeMethods.SetWindowPos(
                    hwnd, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                    NativeConstants.SWP_NOZORDER | NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_ASYNCWINDOWPOS)
                    ? PlacementApplyResult.Requested
                    : FromLastError();
        }
    }

    private static PlacementApplyResult FromLastError() => Marshal.GetLastPInvokeError() switch
    {
        ErrorAccessDenied => PlacementApplyResult.AccessDenied,
        ErrorInvalidWindowHandle => PlacementApplyResult.WindowGone,
        _ => PlacementApplyResult.Requested,
    };
}
