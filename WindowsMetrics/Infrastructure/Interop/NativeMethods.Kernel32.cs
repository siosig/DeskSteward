using System.Runtime.InteropServices;

namespace WindowsMetrics.Infrastructure.Interop;

// kernel32.dll.
internal static partial class NativeMethods
{
    // GetSystemCpuSetInformation is exported only on Windows 10 and later (E-Core determination, ECoreCpuInfo).
    // It is always exported since this app is Windows 11 only, but it is resolved dynamically with GetProcAddress
    // (binding it with a static LibraryImport can cause DllNotFoundException/EntryPointNotFoundException
    //   to be evaluated at type load on old environments, so runtime resolution confines the failure to ECoreCpuInfo alone).
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint GetModuleHandleW(string lpModuleName);

    // The overload above does not accept string? (NULL), so an nint version is added for
    // getting the handle of the calling module itself. In
    // SetWindowsHookExW(WH_KEYBOARD_LL, ..., hMod, 0) of KeyboardHook.Start(), GetModuleHandleW(NULL)
    // (the module containing the executable of the calling process) is used.
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
    public static partial nint GetModuleHandleW(nint lpModuleName);

    // The export name for GetProcAddress is always ASCII (the same byte sequence as UTF-8)
    [LibraryImport("kernel32.dll", EntryPoint = "GetProcAddress", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint GetProcAddress(nint hModule, string lpProcName);

    // Only for ProcessPriorityService.IsAccessibleForControl.
    // .NET's Process class has no direct API for "trying only write access", so
    // it is determined with OpenProcess(PROCESS_SET_INFORMATION, ...).
    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CloseHandle(nint hObject);

    // Only for HotkeyService.BringWindowToFront (avoids the foreground lock with AttachThreadInput).
    [LibraryImport("kernel32.dll")]
    public static partial uint GetCurrentThreadId();

    // Only for WindowFinder.GetProcessNameByPid. A low-privilege API that can be used even with a PROCESS_QUERY_LIMITED_INFORMATION handle
    // and is unlikely to fail across the privilege boundary with elevated processes
    // (works across a wider privilege boundary than GetModuleFileNameEx or Process.MainModule).
    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool QueryFullProcessImageNameW(
        nint hProcess, uint dwFlags, ref char lpExeName, ref uint lpdwSize);
}
