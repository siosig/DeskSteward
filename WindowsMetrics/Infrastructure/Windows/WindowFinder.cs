using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Services.Abstractions.Windows;

namespace WindowsMetrics.Infrastructure.Windows;

/// <summary>
/// Helper for resolving windows and process names. Used by the single-instance check of the hotkey commands.
/// </summary>
public sealed class WindowFinder(TimeProvider timeProvider) : IWindowFinder
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(1);

    private readonly Lock _cacheLock = new();
    private readonly Dictionary<uint, (string Name, DateTimeOffset ExpiresAt)> _processNameCache = [];

    /// <summary>
    /// Finds a visible top-level window of a process with the given executable name (a full path is also accepted;
    /// only the trailing file name part is compared).
    /// </summary>
    /// <param name="exeFullPathOrName">The executable path or file name to compare with.</param>
    /// <returns>The window handle if found, otherwise 0.</returns>
    public nint FindWindowByExeName(string exeFullPathOrName)
    {
        if (string.IsNullOrEmpty(exeFullPathOrName))
        {
            return 0;
        }

        string target = ExtractFileName(exeFullPathOrName).ToLowerInvariant();
        nint found = 0;

        bool EnumProc(nint hwnd, nint lParam)
        {
            // Only visible top-level windows are targeted.
            if (!NativeMethods.IsWindowVisible(hwnd))
            {
                return true;
            }

            if (NativeMethods.GetWindow(hwnd, NativeConstants.GW_OWNER) != 0)
            {
                return true; // A window with an owner is a sub window
            }

            if (NativeMethods.GetWindowTextLengthW(hwnd) == 0)
            {
                return true; // An empty title means a dialog or the like
            }

            string name = GetProcessNameByHwnd(hwnd);
            if (name.Length == 0)
            {
                return true;
            }

            if (string.Equals(name, target, StringComparison.OrdinalIgnoreCase))
            {
                found = hwnd;
                return false; // End of enumeration
            }

            return true;
        }

        NativeMethods.EnumWindows(EnumProc, 0);
        return found;
    }

    /// <summary>
    /// Restores the given window from minimized and brings it to the front. Works around the foreground lock restriction
    /// with a temporary attach via <c>AttachThreadInput</c>.
    /// </summary>
    public bool BringWindowToFront(nint hwnd)
    {
        if (hwnd == 0 || !NativeMethods.IsWindow(hwnd))
        {
            return false;
        }

        if (NativeMethods.IsIconic(hwnd))
        {
            NativeMethods.ShowWindow(hwnd, NativeConstants.SW_RESTORE);
        }

        uint foreThread = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        uint targetThread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        uint currentThread = NativeMethods.GetCurrentThreadId();

        if (foreThread != currentThread)
        {
            NativeMethods.AttachThreadInput(currentThread, foreThread, true);
        }

        if (targetThread != currentThread)
        {
            NativeMethods.AttachThreadInput(currentThread, targetThread, true);
        }

        NativeMethods.BringWindowToTop(hwnd);
        bool result = NativeMethods.SetForegroundWindow(hwnd);

        if (foreThread != currentThread)
        {
            NativeMethods.AttachThreadInput(currentThread, foreThread, false);
        }

        if (targetThread != currentThread)
        {
            NativeMethods.AttachThreadInput(currentThread, targetThread, false);
        }

        return result;
    }

    public string GetProcessNameByHwnd(nint hwnd)
    {
        if (hwnd == 0)
        {
            return string.Empty;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        return GetProcessNameByPid(pid);
    }

    // PID → executable name (trailing part only). Cached with a 1-second TTL.
    // An optimization to reduce OpenProcess/QueryFullProcessImageNameW calls in cases where multiple windows of the
    // same process are looked up during one FindWindowByExeName (EnumWindows) call (browsers, IDEs, etc.).
    // It is called on the synchronous path of a hotkey press, so the aim is to avoid perceptible delay.
    private string GetProcessNameByPid(uint pid)
    {
        if (pid == 0)
        {
            return string.Empty;
        }

        lock (_cacheLock)
        {
            if (_processNameCache.TryGetValue(pid, out (string Name, DateTimeOffset ExpiresAt) cached))
            {
                if (timeProvider.GetUtcNow() < cached.ExpiresAt)
                {
                    return cached.Name;
                }

                _processNameCache.Remove(pid);
            }
        }

        nint hProcess = NativeMethods.OpenProcess(NativeConstants.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == 0)
        {
            return string.Empty;
        }

        try
        {
            Span<char> buffer = stackalloc char[260]; // MAX_PATH
            uint size = (uint)buffer.Length;
            if (!NativeMethods.QueryFullProcessImageNameW(hProcess, 0, ref MemoryMarshal.GetReference(buffer), ref size) || size == 0)
            {
                return string.Empty;
            }

            string name = ExtractFileName(new string(buffer[..(int)size]));

            lock (_cacheLock)
            {
                _processNameCache[pid] = (name, timeProvider.GetUtcNow() + CacheTtl);
            }

            return name;
        }
        finally
        {
            NativeMethods.CloseHandle(hProcess);
        }
    }

    public (nint Hwnd, string ProcessName) GetForegroundTarget()
    {
        nint hwnd = NativeMethods.GetForegroundWindow();
        return hwnd == 0 ? (0, string.Empty) : (hwnd, GetProcessNameByHwnd(hwnd));
    }

    public IReadOnlyList<(nint Hwnd, string ProcessName)> GetVisibleWindows()
    {
        List<(nint Hwnd, string ProcessName)> windows = [];
        NativeMethods.EnumWindows(
            (hwnd, _) =>
            {
                if (NativeMethods.IsWindowVisible(hwnd))
                {
                    windows.Add((hwnd, GetProcessNameByHwnd(hwnd)));
                }
                return true;
            },
            0);
        return windows;
    }

    private static string ExtractFileName(string path)
    {
        int slash = path.LastIndexOfAny(['\\', '/']);
        return slash < 0 ? path : path[(slash + 1)..];
    }
}
