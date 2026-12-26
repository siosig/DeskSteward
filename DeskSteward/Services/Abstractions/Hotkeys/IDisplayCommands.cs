using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IDisplayCommands
{
    CommandError? RotateDisplay(int degrees);
}
