using System.Runtime.InteropServices;

namespace WindowsMetrics.Views.Shell;

internal static partial class NativeMethods
{
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmSetWindowAttribute(nint hwnd, int attribute, in int value, int size);
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct NativePoint
{
    public readonly int X;
    public readonly int Y;
}
