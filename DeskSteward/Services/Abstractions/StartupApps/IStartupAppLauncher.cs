using DeskSteward.Models.StartupApps;

namespace DeskSteward.Services.Abstractions.StartupApps;

public interface IStartupAppLauncher
{
    bool IsRunning(string exePath);

    StartupLaunchResult Launch(string exePath, string arguments);
}
