using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface ISystemCommands
{
    CommandError? Execute(int cmdId, string param);
}
