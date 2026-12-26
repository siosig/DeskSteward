using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface ICommandExecutor
{
    CommandError? Execute(int id, string args);
}
