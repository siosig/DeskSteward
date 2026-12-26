using WindowsMetrics.Models.Screens;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.Screens;
using WindowsMetrics.Services.Abstractions.StartupApps;

namespace WindowsMetrics.Tests.StartupApps.Services;

/// <summary><see cref="IStartupAppLauncher"/> that lets the running exes and launch results be specified, and records launch calls.</summary>
internal sealed class FakeStartupAppLauncher : IStartupAppLauncher
{
    public HashSet<string> Running { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>A path not listed yields <see cref="StartupLaunchResult.Started"/>.</summary>
    public Dictionary<string, StartupLaunchResult> Results { get; } = [];

    /// <summary>Launching these paths throws an exception.</summary>
    public HashSet<string> Throwing { get; } = [];

    public List<(string ExePath, string Arguments)> Launched { get; } = [];

    public Action<string>? OnLaunch { get; set; }

    public bool IsRunning(string exePath) => Running.Contains(exePath);

    public StartupLaunchResult Launch(string exePath, string arguments)
    {
        Launched.Add((exePath, arguments));
        OnLaunch?.Invoke(exePath);
        return Throwing.Contains(exePath)
            ? throw new InvalidOperationException("launch failed")
            : Results.GetValueOrDefault(exePath, StartupLaunchResult.Started);
    }
}

/// <summary><see cref="IAppWindowPlacer"/> that lets the windows and placements be specified, and records apply calls.</summary>
internal sealed class FakeAppWindowPlacer : IAppWindowPlacer
{
    public List<AppWindow> Windows { get; } = [];

    public Dictionary<nint, WindowObservation> Observations { get; } = [];

    public int DesktopCount { get; set; } = 1;

    public PlacementApplyResult ApplyResult { get; set; } = PlacementApplyResult.Requested;

    public List<(nint Hwnd, WindowPlacement Target)> Applied { get; } = [];

    public IReadOnlyList<AppWindow> GetAppWindows() => [.. Windows];

    public HashSet<nint> ThrowOnObserve { get; } = [];

    public WindowObservation? Observe(nint hwnd) => ThrowOnObserve.Contains(hwnd)
        ? throw new InvalidOperationException("observe failed")
        : Observations.GetValueOrDefault(hwnd);

    public int GetDesktopCount() => DesktopCount;

    public PlacementApplyResult Apply(nint hwnd, WindowObservation current, WindowPlacement target)
    {
        Applied.Add((hwnd, target));
        return ApplyResult;
    }
}

/// <summary><see cref="IDisplayInfo"/> that returns the specified monitor configuration.</summary>
internal sealed class FakeStartupDisplayInfo : IDisplayInfo
{
    public List<MonitorInfo> Monitors { get; } = [];

    public IReadOnlyList<MonitorInfo> GetMonitors(bool includeDevicePath = false) => Monitors;
}
