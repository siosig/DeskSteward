using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;

namespace DeskSteward.DependencySetup;

internal sealed class LhmProcesses : ILhmProcesses
{
    private const string ProcessName = "LibreHardwareMonitor";
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);

    public ImmutableArray<string> GetExecutablePaths()
    {
        ImmutableArray<string>.Builder paths = ImmutableArray.CreateBuilder<string>();
        foreach (Process process in Process.GetProcessesByName(ProcessName))
        {
            using (process)
            {
                try
                {
                    if (process.MainModule?.FileName is { } path)
                    {
                        paths.Add(path);
                    }
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException)
                {
                    // The process exited or denies access, so its path cannot be read.
                }
            }
        }

        return paths.ToImmutable();
    }

    public void StopAll()
    {
        long started = Stopwatch.GetTimestamp();
        foreach (Process process in Process.GetProcessesByName(ProcessName))
        {
            using (process)
            {
                try
                {
                    process.Kill();
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException)
                {
                    // Already exiting or not killable; the wait below decides which.
                }
            }
        }

        while (IsRunning())
        {
            if (Stopwatch.GetElapsedTime(started) >= StopTimeout)
            {
                throw new DependencySetupException(
                    "It is running and could not be stopped.",
                    "Exit LibreHardwareMonitor from the notification area.");
            }

            Thread.Sleep(PollInterval);
        }
    }

    private static bool IsRunning()
    {
        Process[] processes = Process.GetProcessesByName(ProcessName);
        foreach (Process process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }
}
