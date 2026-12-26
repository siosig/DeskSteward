using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface IVolumeCommands
{
    CommandError? AdjustVolume(float delta);

    CommandError? ToggleMute();

    CommandError? ExecuteVolumeCommand(string param);
}
