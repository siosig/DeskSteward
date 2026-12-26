using System.ComponentModel;
using System.Diagnostics;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;
using DeskSteward.Services.Abstractions.Priority;

namespace DeskSteward.Infrastructure.Hotkeys;

/// <summary>Terminates the foreground process, changes its priority, and launches applications.</summary>
/// <param name="priorityServiceFactory">Returns a new instance per call. The number of denials identifies the reason for failure.</param>
public sealed class ProcessCommands(Func<IProcessPriorityService> priorityServiceFactory) : IProcessCommands
{
    public CommandError? KillForegroundProcess()
    {
        if (ForegroundProcessId() is not uint pid)
        {
            return CommandError.ApiCallFailed;
        }

        try
        {
            using Process process = Process.GetProcessById((int)pid);
            process.Kill();
            return null;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
        {
            return CommandError.AccessDenied;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Includes the case where the target exits right after the foreground was obtained.
            return CommandError.ApiCallFailed;
        }
    }

    public CommandError? SetForegroundProcessPriority(ProcessPriorityClass priorityClass)
    {
        if (ForegroundProcessId() is not uint pid)
        {
            return CommandError.ApiCallFailed;
        }

        IProcessPriorityService priorityService = priorityServiceFactory();
        if (priorityService.SetPriority((int)pid, priorityClass))
        {
            return null;
        }

        return priorityService.AccessDeniedCount > 0 ? CommandError.AccessDenied : CommandError.ApiCallFailed;
    }

    public CommandError? LaunchApp(string exe, string args, string workDir, bool asAdmin = false, int cmdShow = 0)
    {
        if (string.IsNullOrEmpty(exe))
        {
            return CommandError.InvalidCommand;
        }

        ProcessStartInfo startInfo = new(exe)
        {
            Arguments = args,
            WorkingDirectory = workDir,
            UseShellExecute = true,
            Verb = asAdmin ? "runas" : string.Empty,
            WindowStyle = cmdShow switch
            {
                1 => ProcessWindowStyle.Maximized,
                2 => ProcessWindowStyle.Minimized,
                _ => ProcessWindowStyle.Normal,
            },
        };

        try
        {
            Process.Start(startInfo)?.Dispose();
            return null;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode is 5 or 740 or 1223)
        {
            // 1223 means the UAC prompt was declined.
            return CommandError.AccessDenied;
        }
        catch (Win32Exception)
        {
            return CommandError.ApiCallFailed;
        }
    }

    private static uint? ForegroundProcessId()
    {
        nint hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == 0)
        {
            return null;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == 0 ? null : pid;
    }
}
