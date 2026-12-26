using System.Runtime.InteropServices;

namespace WindowsMetrics.Infrastructure.Interop;

// winmm.dll. Used to open and close the CD tray (MCI) in MediaCommands.
internal static partial class NativeMethods
{
    [LibraryImport("winmm.dll", EntryPoint = "mciSendStringW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int mciSendStringW(string lpszCommand, nint lpszReturnString, uint cchReturn, nint hwndCallback);
}
