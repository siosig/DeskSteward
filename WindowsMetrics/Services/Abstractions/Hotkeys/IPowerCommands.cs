using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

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
