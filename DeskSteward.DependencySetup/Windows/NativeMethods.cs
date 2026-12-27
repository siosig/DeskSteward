using System.Runtime.InteropServices;

namespace DeskSteward.DependencySetup;

internal static partial class NativeMethods
{
    public const uint ServiceNoChange = 0xFFFFFFFF;
    public const uint ServiceAutoStart = 2;
    public const uint CurrentSession = 0xFFFFFFFF;
    public const int WtsUserName = 5;
    public const int WtsDomainName = 7;
    public const uint MessageBoxIconError = 0x10;
    public const uint MessageBoxIconWarning = 0x30;
    public const uint MessageBoxSetForeground = 0x00010000;
    public const uint MessageBoxTopmost = 0x00040000;

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ChangeServiceConfigW(
        SafeHandle service,
        uint serviceType,
        uint startType,
        uint errorControl,
        string? binaryPathName,
        string? loadOrderGroup,
        nint tagId,
        string? dependencies,
        string? serviceStartName,
        string? password,
        string? displayName);

    [LibraryImport("kernel32.dll")]
    public static partial uint GetOEMCP();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static unsafe partial uint GetFinalPathNameByHandleW(SafeHandle file, char* path, uint length, uint flags);

    [LibraryImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WTSQuerySessionInformationW(
        nint server, uint sessionId, int infoClass, out nint buffer, out uint bytesReturned);

    [LibraryImport("wtsapi32.dll")]
    public static partial void WTSFreeMemory(nint memory);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial int MessageBoxW(nint window, string text, string caption, uint type);
}
