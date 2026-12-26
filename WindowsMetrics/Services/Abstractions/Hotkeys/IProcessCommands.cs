using System.Diagnostics;
using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface IProcessCommands
{
    CommandError? KillForegroundProcess();

    CommandError? SetForegroundProcessPriority(ProcessPriorityClass priorityClass);

    CommandError? LaunchApp(string exe, string args, string workDir, bool asAdmin = false, int cmdShow = 0);
}
