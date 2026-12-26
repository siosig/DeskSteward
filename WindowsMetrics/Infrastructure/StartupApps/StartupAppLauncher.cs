using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.StartupApps;

namespace WindowsMetrics.Infrastructure.StartupApps;

/// <summary>Implementation of <see cref="IStartupAppLauncher"/>.</summary>
public sealed class StartupAppLauncher : IStartupAppLauncher
{
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int ErrorElevationRequired = 740;

    /// <inheritdoc />
    public bool IsRunning(string exePath)
    {
        int sessionId;
        using (var current = Process.GetCurrentProcess())
        {
            sessionId = current.SessionId;
        }

        bool running = false;
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exePath)))
        {
            using (process)
            {
                running |= process.SessionId == sessionId;
            }
        }

        return running;
    }

    /// <inheritdoc />
    public StartupLaunchResult Launch(string exePath, string arguments)
    {
        if (!File.Exists(exePath))
        {
            return StartupLaunchResult.FileNotFound;
        }

        try
        {
            // UseShellExecute = true is not used because it shows UAC for an exe that requires elevation.
            var startInfo = new ProcessStartInfo(exePath)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(exePath)),
                Arguments = arguments,
            };
            using var process = Process.Start(startInfo);
            return StartupLaunchResult.Started;
        }
        catch (Win32Exception ex)
        {
            return ex.NativeErrorCode switch
            {
                ErrorFileNotFound or ErrorPathNotFound => StartupLaunchResult.FileNotFound,
                ErrorElevationRequired => StartupLaunchResult.ElevationRequired,
                _ => StartupLaunchResult.Failed,
            };
        }
        catch (InvalidOperationException)
        {
            return StartupLaunchResult.Failed;
        }
    }
}
