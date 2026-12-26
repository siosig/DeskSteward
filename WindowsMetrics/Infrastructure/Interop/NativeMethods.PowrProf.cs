using System.Runtime.InteropServices;

namespace WindowsMetrics.Infrastructure.Interop;

// powrprof.dll.
// PowerSetActiveOverlayScheme / PowerGetActualOverlayScheme are undocumented APIs not listed in
// the Win32 API reference, but they exist in the export table of the DLL.
// C#'s [LibraryImport] is resolved by the P/Invoke marshaller at runtime with LoadLibrary/GetProcAddress, so
// they can be called without an import library for static linking.
// Reference: https://learn.microsoft.com/windows/win32/api/powersetting/nf-powersetting-powersetactivescheme
//      (PowerSetActiveScheme is documented, but the Overlay version is a private API)
internal static partial class NativeMethods
{
    [LibraryImport("powrprof.dll")]
    public static partial uint PowerSetActiveOverlayScheme(Guid overlaySchemeGuid);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerGetActualOverlayScheme(out Guid actualOverlayGuid);

    // https://learn.microsoft.com/windows/win32/api/powrprof/nf-powrprof-setsuspendstate
    [LibraryImport("powrprof.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetSuspendState([MarshalAs(UnmanagedType.Bool)] bool hibernate, [MarshalAs(UnmanagedType.Bool)] bool forceCritical, [MarshalAs(UnmanagedType.Bool)] bool disableWakeEvent);
}
