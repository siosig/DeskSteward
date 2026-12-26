using System.Runtime.InteropServices;

namespace DeskSteward.Infrastructure.Interop;

// dwmapi.dll.
internal static partial class NativeMethods
{
    // https://learn.microsoft.com/windows/win32/api/dwmapi/nf-dwmapi-dwmgetwindowattribute
    [LibraryImport("dwmapi.dll")]
    public static partial int DwmGetWindowAttribute(nint hwnd, uint dwAttribute, out int pvAttribute, uint cbAttribute);
}
