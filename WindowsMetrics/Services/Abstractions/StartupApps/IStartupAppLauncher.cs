using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Services.Abstractions.StartupApps;

public interface IStartupAppLauncher
{
    bool IsRunning(string exePath);

    StartupLaunchResult Launch(string exePath, string arguments);
}
