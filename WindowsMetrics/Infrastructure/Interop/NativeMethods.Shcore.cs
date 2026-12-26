using System.Runtime.InteropServices;

namespace WindowsMetrics.Infrastructure.Interop;

// shcore.dll. Gets the effective DPI per monitor.
// https://learn.microsoft.com/windows/win32/api/shellscalingapi/nf-shellscalingapi-getdpiformonitor
internal static partial class NativeMethods
{
    [LibraryImport("shcore.dll")]
    public static partial int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);
}
