using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IWindowShortcutCommands
{
    CommandError? Execute(int cmdId);
}
