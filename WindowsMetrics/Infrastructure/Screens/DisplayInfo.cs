using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Screens;
using WindowsMetrics.Services.Abstractions.Screens;

namespace WindowsMetrics.Infrastructure.Screens;

using Point = System.Drawing.Point;

/// <summary>モニターの列挙と DPI の取得。結果は保持しないので、頻繁に呼ぶ側が保持する。</summary>
public sealed class DisplayInfo : IDisplayInfo
{
    /// <summary>EnumDisplayMonitors の列挙順で返す。</summary>
    /// <param name="includeDevicePath">
    /// true のときだけ DevicePath を引く。不要な呼び出し側に API 呼び出しを増やさないため。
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
                // 情報を取れないモニターは飛ばして列挙を続ける。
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

    /// <summary>プライマリを返す。印の付いたものが無ければ列挙の先頭、モニターが無ければ null。</summary>
    public MonitorInfo? GetPrimaryMonitor()
    {
        IReadOnlyList<MonitorInfo> monitors = GetMonitors();
        return monitors.FirstOrDefault(m => m.IsPrimary) ?? (monitors.Count > 0 ? monitors[0] : null);
    }

    /// <summary>指定の仮想画面座標を含む（外なら最寄りの）モニターの DPI。</summary>
    public static uint GetDpiForPoint(Point point)
    {
        var pt = new POINT { X = point.X, Y = point.Y };
        nint hMonitor = NativeMethods.MonitorFromPoint(pt, NativeConstants.MONITOR_DEFAULTTONEAREST);
        GetEffectiveDpi(hMonitor, out uint dpiX, out _);
        return dpiX;
    }

    // 失敗時の out 引数は呼び出し前の値を引き継がないので、戻り値を見て 96 にする。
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

    // EDD_GET_DEVICE_INTERFACE_NAME を付けると DeviceID にデバイスインターフェイス名が入る。
    // 有効でミラーリングでない最初の項目を採る（PowerToys FancyZones と同じ方法）。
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
