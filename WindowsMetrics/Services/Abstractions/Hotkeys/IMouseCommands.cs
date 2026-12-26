using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface IMouseCommands
{
    CommandError? Execute(int cmdId);
}
