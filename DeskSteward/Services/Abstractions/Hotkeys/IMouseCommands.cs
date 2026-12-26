using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IMouseCommands
{
    CommandError? Execute(int cmdId);
}
