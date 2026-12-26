using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Services.Abstractions.Priority;

namespace WindowsMetrics.Infrastructure.Priority;

/// <summary>
/// Implementation of <see cref="IProcessPriorityService"/> on <see cref="Process"/>.
/// </summary>
/// <remarks>
/// Only <see cref="IsAccessibleForControl(string)"/> has to try the write permission itself
/// (OpenProcess with PROCESS_SET_INFORMATION), which <see cref="Process"/> has no API for.
/// </remarks>
public sealed class ProcessPriorityService : IProcessPriorityService
{
    private const int ErrorAccessDenied = 5;

    private int _accessDeniedCount;

    /// <summary>Cumulative count of failures due to lack of administrator rights.</summary>
    public int AccessDeniedCount => _accessDeniedCount;

    public IReadOnlyList<ProcessPriorityEntry> GetProcessPriorities(string processNameNoExt)
    {
        List<ProcessPriorityEntry> result = [];
        foreach (Process process in Process.GetProcessesByName(processNameNoExt))
        {
            using (process)
            {
                try
                {
                    result.Add(new ProcessPriorityEntry(process.Id, process.PriorityClass));
                }
                catch (Win32Exception ex) when (IsAccessDenied(ex))
                {
                    Interlocked.Increment(ref _accessDeniedCount);
                }
                catch (InvalidOperationException)
                {
                    // Skip cases such as a process that exited after enumeration.
                }
            }
        }
        return result;
    }

    public bool SetPriority(int processId, ProcessPriorityClass priorityClass)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            process.PriorityClass = priorityClass;
            return true;
        }
        catch (Win32Exception ex) when (IsAccessDenied(ex))
        {
            Interlocked.Increment(ref _accessDeniedCount);
            return false;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    public nint? GetAffinity(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.ProcessorAffinity;
        }
        catch (Win32Exception ex) when (IsAccessDenied(ex))
        {
            Interlocked.Increment(ref _accessDeniedCount);
            return null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    public bool SetAffinity(int processId, nint affinityMask)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            process.ProcessorAffinity = affinityMask;
            return true;
        }
        catch (Win32Exception ex) when (IsAccessDenied(ex))
        {
            Interlocked.Increment(ref _accessDeniedCount);
            return false;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    public bool IsAccessibleForControl(string processNameNoExt)
    {
        Process[] processes = Process.GetProcessesByName(processNameNoExt);
        try
        {
            if (processes.Length == 0)
            {
                return true; // No matching process: cannot be determined (do not show the warning color)
            }

            foreach (Process process in processes)
            {
                nint handle = NativeMethods.OpenProcess(NativeConstants.PROCESS_SET_INFORMATION, false, (uint)process.Id);
                if (handle != 0)
                {
                    NativeMethods.CloseHandle(handle);
                    return true; // One controllable process is enough
                }

                // A failure other than access denied cannot be judged, so treat it as accessible.
                if (Marshal.GetLastPInvokeError() != ErrorAccessDenied)
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }
    }

    /// <summary>
    /// Names of the running processes with the .exe extension, deduplicated and sorted ignoring case.
    /// Processes that cannot be read are ignored.
    /// </summary>
    public IReadOnlyList<string> GetRunningProcessNames() => EnumerateDistinctProcessNames();

    public static IReadOnlyList<string> EnumerateDistinctProcessNames()
    {
        SortedSet<string> names = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    names.Add(process.ProcessName + ".exe");
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                {
                    // Lack of permission, or the process exited after enumeration.
                }
            }
        }
        return [.. names];
    }

    private static bool IsAccessDenied(Win32Exception ex) => ex.NativeErrorCode == ErrorAccessDenied;
}
