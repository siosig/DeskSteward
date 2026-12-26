using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Infrastructure.Hotkeys;

using Rectangle = System.Drawing.Rectangle;

/// <summary>Operations on the foreground window, such as maximize, move, and transparency.</summary>
public sealed class WindowCommands : IWindowCommands
{
    // https://learn.microsoft.com/windows/win32/winmsg/wm-close
    private const uint WmClose = 0x0010;
    private const uint WmCommand = 0x0111;

    // The "show desktop" command accepted by Shell_TrayWnd (depends on an undocumented implementation).
    private const nuint ShellShowDesktopCommandId = 407;

    private const int WsExTopmost = 0x00000008;

    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setlayeredwindowattributes
    private const uint LwaAlpha = 0x00000002;

    public CommandError? MinimizeActiveWindow()
    {
        nint hwnd = GetForegroundOrNull();
        if (hwnd == 0)
        {
            return CommandError.ApiCallFailed;
        }

        NativeMethods.ShowWindow(hwnd, NativeConstants.SW_MINIMIZE);
        return null;
    }

    public CommandError? MaximizeActiveWindow()
    {
        nint hwnd = GetForegroundOrNull();
        WINDOWPLACEMENT placement = WINDOWPLACEMENT.Create();
        if (hwnd == 0 || !NativeMethods.GetWindowPlacement(hwnd, ref placement))
        {
            return CommandError.ApiCallFailed;
        }

        NativeMethods.ShowWindow(
            hwnd,
            placement.ShowCmd == NativeConstants.SW_SHOWMAXIMIZED ? NativeConstants.SW_RESTORE : NativeConstants.SW_MAXIMIZE);
        return null;
    }

    public CommandError? CloseActiveWindow()
    {
        nint hwnd = GetForegroundOrNull();
        if (hwnd == 0)
        {
            return CommandError.ApiCallFailed;
        }

        NativeMethods.PostMessageW(hwnd, WmClose, 0, 0);
        return null;
    }

    public CommandError? ShowDesktop()
    {
        nint tray = NativeMethods.FindWindowW("Shell_TrayWnd", null);
        if (tray == 0)
        {
            return CommandError.ApiCallFailed;
        }

        NativeMethods.SendMessageW(tray, WmCommand, ShellShowDesktopCommandId, 0);
        return null;
    }

    public CommandError? ToggleAlwaysOnTop()
    {
        nint hwnd = GetForegroundOrNull();
        if (hwnd == 0)
        {
            return CommandError.ApiCallFailed;
        }

        bool isTopmost = (NativeMethods.GetWindowLongPtrW(hwnd, NativeConstants.GWL_EXSTYLE) & WsExTopmost) != 0;
        NativeMethods.SetWindowPos(
            hwnd,
            isTopmost ? NativeConstants.HWND_NOTOPMOST : NativeConstants.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeConstants.SWP_NOMOVE | NativeConstants.SWP_NOSIZE);
        return null;
    }

    /// <summary>Specifies the degree of transparency (0-255). Alpha is <c>255 − value</c>.</summary>
    public CommandError? SetOpacity(int opacity)
    {
        nint hwnd = GetForegroundOrNull();
        if (hwnd == 0)
        {
            return CommandError.ApiCallFailed;
        }

        int style = NativeMethods.GetWindowLongPtrW(hwnd, NativeConstants.GWL_EXSTYLE);
        if ((style & NativeConstants.WS_EX_LAYERED) == 0)
        {
            NativeMethods.SetWindowLongPtrW(hwnd, NativeConstants.GWL_EXSTYLE, style | NativeConstants.WS_EX_LAYERED);
        }

        byte alpha = (byte)(255 - Math.Clamp(opacity, 0, 255));
        return NativeMethods.SetLayeredWindowAttributes(hwnd, 0, alpha, LwaAlpha) ? null : CommandError.ApiCallFailed;
    }

    public CommandError? CenterWindow()
    {
        nint hwnd = GetForegroundOrNull();
        if (hwnd == 0 || !NativeMethods.GetWindowRect(hwnd, out RECT window) || GetWorkArea(hwnd) is not Rectangle area)
        {
            return CommandError.ApiCallFailed;
        }

        int x = area.Left + ((area.Width - window.Width) / 2);
        int y = area.Top + ((area.Height - window.Height) / 2);
        NativeMethods.SetWindowPos(hwnd, 0, x, y, 0, 0, NativeConstants.SWP_NOSIZE | NativeConstants.SWP_NOZORDER);
        return null;
    }

    public CommandError? SwitchToNextWindow()
    {
        NativeMethods.keybd_event((byte)NativeConstants.VK_MENU, 0, 0, 0);
        NativeMethods.keybd_event((byte)NativeConstants.VK_TAB, 0, 0, 0);
        NativeMethods.keybd_event((byte)NativeConstants.VK_TAB, 0, NativeConstants.KEYEVENTF_KEYUP, 0);
        NativeMethods.keybd_event((byte)NativeConstants.VK_MENU, 0, NativeConstants.KEYEVENTF_KEYUP, 0);
        return null;
    }

    public CommandError? AdjustForegroundOpacityBy(int delta)
    {
        nint hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == 0)
        {
            return CommandError.ApiCallFailed;
        }

        // Treat a window that is not layered, or does not use alpha, as opaque.
        bool read = NativeMethods.GetLayeredWindowAttributes(hwnd, out _, out byte current, out uint flags);
        byte alpha = read && (flags & LwaAlpha) != 0 ? current : (byte)255;
        return SetOpacity(255 - CommandArguments.NextAlpha(alpha, delta));
    }

    public CommandError? MaximizeAll()
    {
        static bool Maximize(nint hwnd, nint lParam)
        {
            if (NativeMethods.IsWindowVisible(hwnd) && !NativeMethods.IsIconic(hwnd))
            {
                NativeMethods.ShowWindow(hwnd, NativeConstants.SW_MAXIMIZE);
            }

            return true;
        }

        NativeMethods.EnumWindows(Maximize, 0);
        return null;
    }

    public CommandError? SnapToRegion(ScreenEdge region)
    {
        nint hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == 0 || GetWorkArea(hwnd) is not Rectangle area)
        {
            return CommandError.ApiCallFailed;
        }

        Rectangle target = ScreenEdgeLayout.Place(area, region);
        NativeMethods.SetWindowPos(hwnd, 0, target.X, target.Y, target.Width, target.Height, NativeConstants.SWP_NOZORDER);
        return null;
    }

    // Work area of the monitor nearest to the window.
    private static Rectangle? GetWorkArea(nint hwnd)
    {
        nint monitor = NativeMethods.MonitorFromWindow(hwnd, NativeConstants.MONITOR_DEFAULTTONEAREST);
        MONITORINFOEXW info = MONITORINFOEXW.Create();
        return NativeMethods.GetMonitorInfoW(monitor, ref info)
            ? new Rectangle(info.RcWork.Left, info.RcWork.Top, info.RcWork.Width, info.RcWork.Height)
            : null;
    }

    // When the desktop itself is in the foreground, treat it as having no target.
    private static nint GetForegroundOrNull()
    {
        nint hwnd = NativeMethods.GetForegroundWindow();
        return hwnd == 0 || hwnd == NativeMethods.GetDesktopWindow() ? 0 : hwnd;
    }
}
