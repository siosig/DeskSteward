using System.ComponentModel;
using System.Diagnostics;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Hotkeys;
using WindowsMetrics.Services.Abstractions.Priority;

namespace WindowsMetrics.Infrastructure.Hotkeys;

/// <summary>前面のプロセスの終了と優先度の変更、アプリケーションの起動。</summary>
/// <param name="priorityServiceFactory">呼び出しごとに新しい実体を返す。拒否の件数で失敗の理由を判別する。</param>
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
            // 前面を取得した直後に対象が終了した場合を含む。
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
            // 1223 は UAC の確認を断った場合。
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
