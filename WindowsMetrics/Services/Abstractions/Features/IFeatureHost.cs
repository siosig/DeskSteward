using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Services.Abstractions.Features;

public interface IFeatureHost
{
    FeatureSettings GetSettingsSnapshot();

    Task ApplyAsync(Action<FeatureSettings> edit);

    FeatureStatus Status { get; }

    DesktopPinStatusSnapshot DesktopPinStatus { get; }

    StartupAppStatusSnapshot StartupAppStatus { get; }

    int AccessDeniedCount { get; }

    /// <summary>Raised on any thread.</summary>
    event Action? StatusChanged;

    void RequestDesktopPinProbe();

    /// <summary>True for each rule whose process cannot be controlled for lack of rights.</summary>
    Task<IReadOnlyList<bool>> ProbeRuleAccessibilityAsync(IReadOnlyList<ProcessPriorityRule> rules);

    Task<IReadOnlyList<string>> GetRunningProcessNamesAsync();

    Task<PlacementCapture> CapturePlacementAsync(string exePath);
}
