using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.Tests.Support.Features;

internal sealed class FakeFeatureHost : IFeatureHost
{
    private Action? _statusChanged;

    public FeatureSettings Settings { get; set; } = new();

    public int ApplyCount { get; private set; }

    public List<string> BlockedProcesses { get; } = [];

    public FeatureStatus Status { get; private set; } = new(IsKurokoRunning: false);

    public DesktopPinStatusSnapshot DesktopPinStatus { get; set; } = DesktopPinStatusSnapshot.Initial;

    public StartupAppStatusSnapshot StartupAppStatus { get; set; } = StartupAppStatusSnapshot.Empty;

    public int AccessDeniedCount { get; set; }

    public bool HasStatusSubscribers => _statusChanged is not null;

    public event Action? StatusChanged
    {
        add => _statusChanged += value;
        remove => _statusChanged -= value;
    }

    public FeatureSettings GetSettingsSnapshot() => Settings.Clone();

    public Task ApplyAsync(Action<FeatureSettings> edit)
    {
        ApplyCount++;
        edit(Settings);
        Settings.Clamp();
        return Task.CompletedTask;
    }

    public void SetKurokoRunning(bool running)
    {
        Status = new FeatureStatus(running);
        _statusChanged?.Invoke();
    }

    public void RaiseStatusChanged() => _statusChanged?.Invoke();

    public void RequestDesktopPinProbe()
    {
    }

    public Task<IReadOnlyList<bool>> ProbeRuleAccessibilityAsync(IReadOnlyList<ProcessPriorityRule> rules) =>
        Task.FromResult<IReadOnlyList<bool>>([.. rules.Select(r => BlockedProcesses.Contains(r.ProcessName))]);

    public Task<IReadOnlyList<string>> GetRunningProcessNamesAsync() => Task.FromResult<IReadOnlyList<string>>([]);

    public Task<PlacementCapture> CapturePlacementAsync(string exePath) =>
        Task.FromResult(new PlacementCapture(null, PlacementCaptureError.NotRunning));
}
