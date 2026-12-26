namespace WindowsMetrics.Infrastructure.Interop;

internal static class NativeConstants
{
    // ---- BitBlt raster operations ----
    public const uint SRCCOPY = 0x00CC0020;

    // ---- Window styles ----
    public const int WS_POPUP = unchecked((int)0x80000000);
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;

    // ---- GetWindowLongPtrW/SetWindowLongPtrW (getting and setting extended styles) ----
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getwindowlongptrw
    public const int GWL_EXSTYLE = -20;

    // ---- Messages ----
    public const int WM_WINDOWPOSCHANGING = 0x0046;
    public const int WM_SIZE = 0x0005;
    public const int WM_DPICHANGED = 0x02E0;
    public const int WM_DISPLAYCHANGE = 0x007E;
    public const int WM_SETTINGCHANGE = 0x001A;
    public const int WM_IME_CONTROL = 0x0283;
    // For dragging the background image.
    // https://learn.microsoft.com/windows/win32/winmsg/wm-enable
    public const int WM_ENABLE = 0x000A;
    // https://learn.microsoft.com/windows/win32/menurc/wm-setcursor
    public const int WM_SETCURSOR = 0x0020;
    // https://learn.microsoft.com/windows/win32/inputdev/wm-mouseactivate
    public const int WM_MOUSEACTIVATE = 0x0021;
    // MA_NOACTIVATE: return value for WM_MOUSEACTIVATE (suppresses activation).
    // https://learn.microsoft.com/windows/win32/inputdev/wm-mouseactivate
    public const int MA_NOACTIVATE = 3;
    // HTCLIENT: low word of lParam of WM_SETCURSOR/WM_NCHITTEST (inside the client area).
    // https://learn.microsoft.com/windows/win32/inputdev/wm-nchittest
    public const int HTCLIENT = 1;
    // https://learn.microsoft.com/windows/win32/inputdev/wm-mousemove
    public const int WM_MOUSEMOVE = 0x0200;
    // https://learn.microsoft.com/windows/win32/inputdev/wm-lbuttonup
    public const int WM_LBUTTONUP = 0x0202;
    // https://learn.microsoft.com/windows/win32/inputdev/wm-lbuttondblclk
    public const int WM_LBUTTONDBLCLK = 0x0203;
    // https://learn.microsoft.com/windows/win32/inputdev/wm-capturechanged
    public const int WM_CAPTURECHANGED = 0x0215;
    // MK_LBUTTON: low word of wParam of WM_MOUSEMOVE etc. (left button pressed flag).
    // https://learn.microsoft.com/windows/win32/inputdev/wm-mousemove
    public const int MK_LBUTTON = 0x0001;
    // Base of window-internal messages (WM_APP_CONTROL_KEY, etc.).
    // https://learn.microsoft.com/windows/win32/winmsg/wm-app
    public const int WM_APP = 0x8000;
    public const int SIZE_MINIMIZED = 1;
    public const int SPI_SETWORKAREA = 0x002F;
    public const nint IMC_GETOPENSTATUS = 0x0005;

    // ---- Cursors (LoadCursorW, for dragging the background image) ----
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-loadcursorw
    public const int IDC_SIZEALL = 32646;

    // ---- SetWindowPos ----
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowpos
    public const uint SWP_FRAMECHANGED = 0x0020;
    public static readonly nint HWND_BOTTOM = 1;
    public static readonly nint HWND_TOPMOST = -1;
    public static readonly nint HWND_NOTOPMOST = -2;

    // ---- ShowWindow ----
    public const int SW_HIDE = 0;
    public const int SW_SHOWNOACTIVATE = 4;
    public const int SW_MINIMIZE = 6;
    public const int SW_MAXIMIZE = 3;
    public const int SW_RESTORE = 9;
    // As the comparison value for WINDOWPLACEMENT.ShowCmd, the name SW_SHOWMAXIMIZED is used by Win32 convention
    // (the value is 3, same as SW_MAXIMIZE). For WindowCommands.MaximizeActiveWindow.
    public const int SW_SHOWMAXIMIZED = 3;
    // Placement of startup apps (AppWindowPlacer).
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-showwindow
    public const int SW_SHOWMINIMIZED = 2;
    public const int SW_SHOWMINNOACTIVE = 7;
    // https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-windowplacement
    public const uint WPF_RESTORETOMAXIMIZED = 0x0002;
    public const uint WPF_ASYNCWINDOWPLACEMENT = 0x0004;
    // https://learn.microsoft.com/windows/win32/winmsg/window-styles
    public const int GWL_STYLE = -16;
    public const int WS_CAPTION = 0x00C00000;
    public const int WS_THICKFRAME = 0x00040000;
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowpos
    public const uint SWP_ASYNCWINDOWPOS = 0x4000;
    // https://learn.microsoft.com/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute
    public const uint DWMWA_CLOAKED = 14;
    public const int DWM_CLOAKED_APP = 1;

    // ---- UpdateLayeredWindow ----
    public const uint ULW_ALPHA = 0x00000002;
    public const byte AC_SRC_OVER = 0x00;
    public const byte AC_SRC_ALPHA = 0x01;

    // ---- Hooks ----
    public const int WH_KEYBOARD_LL = 13;
    public const int WH_MOUSE_LL = 14;
    public const int HC_ACTION = 0;

    // ---- Message loop of the dedicated HookEngine thread ----
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-msgwaitformultipleobjects
    public const uint QS_ALLINPUT = 0x04FF;
    public const uint WAIT_OBJECT_0 = 0x00000000;
    public const uint PM_REMOVE = 0x0001;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_SYSKEYDOWN = 0x0104;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_RBUTTONDOWN = 0x0204;
    public const uint WM_MBUTTONDOWN = 0x0207;
    public const uint WM_XBUTTONDOWN = 0x020B;
    public const uint WM_MOUSEWHEEL = 0x020A;
    public const uint WM_MOUSEHWHEEL = 0x020E;

    // ---- WinEvent (monitors only foreground changes. Focus changes are not used because they fire
    //     in large numbers on control transitions within an app and waste the debounce) ----
    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000;

    // ---- Window enumeration (WindowFinder: looks for an existing window when launching a hotkey with multInst=false) ----
    public const uint GW_OWNER = 4;

    // ---- Getting process information (WindowFinder.GetProcessNameByPid) ----
    // https://learn.microsoft.com/windows/win32/procthread/process-security-and-access-rights
    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    // ---- Hotkeys ----
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;

    // ---- SendMessageTimeout ----
    public const uint SMTO_ABORTIFHUNG = 0x0002;

    // ---- Input sending ----
    public const uint INPUT_MOUSE = 0;
    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_KEYUP = 0x0002;
    public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP = 0x0004;
    public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    public const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    public const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    public const uint MOUSEEVENTF_WHEEL = 0x0800;
    public const uint MOUSEEVENTF_MOVE = 0x0001;
    // Flag indicating that MouseCommands.MoveMouse (absolute coordinate movement) uses normalized coordinates (0-65535).
    public const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
    // Standard value for one notch of the mouse wheel. Used to compute mouseData in MouseCommands.MouseScroll.
    public const uint WHEEL_DELTA = 120;

    // ---- GetSystemMetrics (MouseCommands.MoveMouse: gets the screen size for normalization in absolute coordinate movement) ----
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getsystemmetrics
    public const int SM_CXSCREEN = 0;
    public const int SM_CYSCREEN = 1;
    // SM_CXDRAG/SM_CYDRAG: movement threshold regarded as the start of a drag (for dragging the background image).
    public const int SM_CXDRAG = 68;
    public const int SM_CYDRAG = 69;

    // ---- Virtual keys (detection of IME toggle and language switch keys) ----
    public const int VK_KANJI = 0x19;
    public const int VK_CONVERT = 0x1C;
    public const int VK_NONCONVERT = 0x1D;
    public const int VK_MEDIA_PLAY_PAUSE = 0xB3;
    public const int VK_MEDIA_STOP = 0xB2;
    public const int VK_MEDIA_NEXT_TRACK = 0xB0;
    public const int VK_MEDIA_PREV_TRACK = 0xB1;
    public const int VK_VOLUME_MUTE = 0xAD;
    public const int VK_VOLUME_UP = 0xAF;
    public const int VK_VOLUME_DOWN = 0xAE;
    public const int VK_SNAPSHOT = 0x2C;
    public const int VK_MENU = 0x12;
    public const int VK_TAB = 0x09;
    public const int VK_LWIN = 0x5B;
    public const int VK_RWIN = 0x5C;
    // VK_CONTROL/VK_LCONTROL/VK_RCONTROL: for detecting Ctrl when dragging the background image.
    // https://learn.microsoft.com/windows/win32/inputdev/virtual-key-codes
    public const int VK_CONTROL = 0x11;
    public const int VK_LCONTROL = 0xA2;
    public const int VK_RCONTROL = 0xA3;

    // ---- Power overlay GUIDs ----
    // Best power efficiency
    public static readonly Guid GuidPowerOverlayBestPowerEfficiency = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    // Balanced = GUID_NULL
    public static readonly Guid GuidPowerOverlayBalanced = Guid.Empty;
    // Best performance
    public static readonly Guid GuidPowerOverlayBestPerformance = new("ded574b5-45a0-4f42-8737-46345c09c238");

    // ---- DPI ----
    public const int MDT_EFFECTIVE_DPI = 0;
    // https://learn.microsoft.com/windows/win32/hidpi/dpi-awareness-context
    public static readonly nint DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4;

    // ---- Process access rights (only for ProcessPriorityService.IsAccessibleForControl) ----
    public const uint PROCESS_SET_INFORMATION = 0x0200;

    // ---- Monitors (dwFlags of MonitorFromPoint/MonitorFromWindow) ----
    public const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    // Primary monitor flag set in MONITORINFOEXW.DwFlags.
    // https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-monitorinfo
    public const uint MONITORINFOF_PRIMARY = 0x00000001;

    // ---- Monitor identifiers (EnumDisplayDevicesW) ----
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-enumdisplaydevicesw
    public const uint EDD_GET_DEVICE_INTERFACE_NAME = 0x00000001;
    // Bits of DISPLAY_DEVICEW.StateFlags.
    // https://learn.microsoft.com/windows/win32/api/wingdi/ns-wingdi-display_devicew
    public const uint DISPLAY_DEVICE_ACTIVE = 0x00000001;
    public const uint DISPLAY_DEVICE_MIRRORING_DRIVER = 0x00000008;
}
