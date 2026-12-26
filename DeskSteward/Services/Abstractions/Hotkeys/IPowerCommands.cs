using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IPowerCommands
{
    CommandError? Shutdown();

    CommandError? Restart();

    CommandError? Sleep();

    CommandError? LogOff();

    CommandError? TurnOffMonitor();

    CommandError? LockWorkstation();

    CommandError? Hibernate();
}
