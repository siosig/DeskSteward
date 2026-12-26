using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface IDisplayCommands
{
    CommandError? RotateDisplay(int degrees);
}
