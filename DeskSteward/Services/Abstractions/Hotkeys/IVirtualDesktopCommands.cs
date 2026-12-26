using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IVirtualDesktopCommands
{
    CommandError? SwitchNext();

    CommandError? SwitchPrevious();

    CommandError? CreateNew();

    CommandError? CloseCurrent();

    CommandError? MoveForegroundWindow(int cmdId);
}
