using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface IWindowShortcutCommands
{
    CommandError? Execute(int cmdId);
}
