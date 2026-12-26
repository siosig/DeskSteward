using System.Runtime.InteropServices;

namespace WindowsMetrics.Infrastructure.Interop;

// advapi32.dll. Only for obtaining SeShutdownPrivilege
// (3 steps: OpenProcessToken → LookupPrivilegeValueW → AdjustTokenPrivileges).
internal static partial class NativeMethods
{
    // https://learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-openprocesstoken
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool OpenProcessToken(nint processHandle, uint desiredAccess, out nint tokenHandle);

    // https://learn.microsoft.com/windows/win32/api/winbase/nf-winbase-lookupprivilegevaluew
    [LibraryImport("advapi32.dll", EntryPoint = "LookupPrivilegeValueW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool LookupPrivilegeValueW(string? lpSystemName, string lpName, out LUID lpLuid);

    // https://learn.microsoft.com/windows/win32/api/securitybaseapi/nf-securitybaseapi-adjusttokenprivileges
    // PreviousState / ReturnLengthInBytes are always NULL, so they are declared as nint.
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AdjustTokenPrivileges(
        nint tokenHandle,
        [MarshalAs(UnmanagedType.Bool)] bool disableAllPrivileges,
        ref TOKEN_PRIVILEGES newState,
        uint bufferLengthInBytes,
        nint previousState,
        nint returnLengthInBytes);
}

// https://learn.microsoft.com/windows/win32/api/ntdef/ns-ntdef-luid
[StructLayout(LayoutKind.Sequential)]
internal struct LUID
{
    public uint LowPart;
    public int HighPart;
}

// https://learn.microsoft.com/windows/win32/api/winnt/ns-winnt-token_privileges
// Privileges is originally a variable-length array of LUID_AND_ATTRIBUTES (Privileges[ANYSIZE_ARRAY]), but
// it is used only to enable the single SeShutdownPrivilege, so
// with PrivilegeCount=1 fixed, one LUID_AND_ATTRIBUTES (Luid + Attributes) is
// embedded directly as fields (the standard simplification for handling a one-element variable-length array structure with P/Invoke).
[StructLayout(LayoutKind.Sequential)]
internal struct TOKEN_PRIVILEGES
{
    public uint PrivilegeCount;
    public LUID Luid;
    public uint Attributes;
}
