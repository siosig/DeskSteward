using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IVolumeCommands
{
    CommandError? AdjustVolume(float delta);

    CommandError? ToggleMute();

    CommandError? ExecuteVolumeCommand(string param);
}
