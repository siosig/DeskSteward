using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Screens;
using DeskSteward.Services.Abstractions.Screens;

namespace DeskSteward.Infrastructure.Screens;

using Point = System.Drawing.Point;

/// <summary>Enumerates monitors and gets DPI. Results are not retained, so frequent callers keep them.</summary>
public sealed class DisplayInfo : IDisplayInfo
{
    /// <summary>Returns them in EnumDisplayMonitors enumeration order.</summary>
    /// <param name="includeDevicePath">
    /// Look up DevicePath only when true, to avoid adding API calls for callers that do not need it.
    /// </param>
    public IReadOnlyList<MonitorInfo> GetMonitors(bool includeDevicePath = false)
    {
        using var _ = DpiAwarenessScope.EnterPerMonitorV2();
        List<MonitorInfo> monitors = [];

        bool EnumProc(nint hMonitor, nint hdcMonitor, ref RECT lprcMonitor, nint dwData)
        {
            var info = MONITORINFOEXW.Create();
            if (!NativeMethods.GetMonitorInfoW(hMonitor, ref info))
            {
                // Skip monitors whose information cannot be obtained and continue enumerating.
                return true;
            }

            GetEffectiveDpi(hMonitor, out uint dpiX, out uint dpiY);
            string deviceName = info.SzDevice.ToString();
            string devicePath = includeDevicePath ? GetDevicePath(deviceName) : string.Empty;

            monitors.Add(new MonitorInfo(
                MonitorRect: ToRectangle(info.RcMonitor),
                WorkRect: ToRectangle(info.RcWork),
                IsPrimary: (info.DwFlags & NativeConstants.MONITORINFOF_PRIMARY) != 0,
                DpiX: dpiX,
                DpiY: dpiY,
                DeviceName: deviceName,
                DevicePath: devicePath));
            return true;
        }

        NativeMethods.EnumDisplayMonitors(0, 0, EnumProc, 0);
        return monitors;
    }

    /// <summary>Returns the primary. If none is marked, the first enumerated; null if there are no monitors.</summary>
    public MonitorInfo? GetPrimaryMonitor()
    {
        IReadOnlyList<MonitorInfo> monitors = GetMonitors();
        return monitors.FirstOrDefault(m => m.IsPrimary) ?? (monitors.Count > 0 ? monitors[0] : null);
    }

    /// <summary>DPI of the monitor containing the given virtual screen coordinates (or the nearest one if outside).</summary>
    public static uint GetDpiForPoint(Point point)
    {
        var pt = new POINT { X = point.X, Y = point.Y };
        nint hMonitor = NativeMethods.MonitorFromPoint(pt, NativeConstants.MONITOR_DEFAULTTONEAREST);
        GetEffectiveDpi(hMonitor, out uint dpiX, out _);
        return dpiX;
    }

    // The out arguments do not keep their pre-call values on failure, so check the return value and use 96.
    private static void GetEffectiveDpi(nint hMonitor, out uint dpiX, out uint dpiY)
    {
        int hr = NativeMethods.GetDpiForMonitor(hMonitor, NativeConstants.MDT_EFFECTIVE_DPI, out dpiX, out dpiY);
        if (hr != 0)
        {
            dpiX = 96;
            dpiY = 96;
        }
    }

    private static Rectangle ToRectangle(RECT rect) => Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);

    // With EDD_GET_DEVICE_INTERFACE_NAME, DeviceID holds the device interface name.
    // Take the first entry that is active and not mirroring (same method as PowerToys FancyZones).
    private static string GetDevicePath(string deviceName)
    {
        for (uint index = 0; ; index++)
        {
            var device = DISPLAY_DEVICEW.Create();
            if (!NativeMethods.EnumDisplayDevicesW(deviceName, index, ref device, NativeConstants.EDD_GET_DEVICE_INTERFACE_NAME))
            {
                return string.Empty;
            }

            bool isActive = (device.StateFlags & NativeConstants.DISPLAY_DEVICE_ACTIVE) != 0;
            bool isMirroring = (device.StateFlags & NativeConstants.DISPLAY_DEVICE_MIRRORING_DRIVER) != 0;
            if (isActive && !isMirroring)
            {
                return device.DeviceID.ToString();
            }
        }
    }
}
