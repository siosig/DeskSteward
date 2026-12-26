using System.Diagnostics;
using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IProcessCommands
{
    CommandError? KillForegroundProcess();

    CommandError? SetForegroundProcessPriority(ProcessPriorityClass priorityClass);

    CommandError? LaunchApp(string exe, string args, string workDir, bool asAdmin = false, int cmdShow = 0);
}
