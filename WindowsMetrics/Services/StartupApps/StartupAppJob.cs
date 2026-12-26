using WindowsMetrics.Models.Screens;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.StartupApps;

namespace WindowsMetrics.Services.StartupApps;

/// <summary>Holds the state of one item with a saved placement, and handles one patrol pass.</summary>
/// <param name="app">Copy of the item that has a placement.</param>
internal sealed class StartupAppJob(StartupApp app, IAppWindowPlacer placer, TimeProvider time)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan FramelessDelay = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan StableFor = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StableForUncertain = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ApplyInterval = TimeSpan.FromSeconds(1);
    private const int MaxApplyCount = 10;

    private readonly WindowPlacement _saved = app.Placement ?? throw new ArgumentException("There is no placement.", nameof(app));
    private readonly long _startedAt = time.GetTimestamp();
    private readonly Dictionary<nint, long> _framelessFirstSeen = [];
    private nint _current;
    private long? _stableSince;
    private long? _lastApply;
    private int _applyCount;
    private bool _everSelected;
    private bool _stableUncertain;

    public string ExeFileName { get; } = app.ExeFileName();

    /// <summary>Whether there is a candidate window for this item.</summary>
    public bool HasCandidate(IReadOnlyList<AppWindow> windows) => windows.Any(IsMine);

    /// <summary>Processing for one pass. Returns the final state if finished, or null if it continues.</summary>
    public StartupAppState? Tick(IReadOnlyList<AppWindow> windows, int desktopCount, IReadOnlyList<MonitorInfo> monitors)
    {
        long now = time.GetTimestamp();
        List<AppWindow> candidates = [.. windows.Where(IsMine)];
        AppWindow? selected = WindowSelector.Select(candidates, _current, EligibleFrameless(candidates, now));
        if (selected is not null && selected.Hwnd != _current)
        {
            _current = selected.Hwnd;
            _stableSince = null;
            _lastApply = null;
            _applyCount = 0;
        }

        WindowObservation? observation = selected is null ? null : placer.Observe(selected.Hwnd);
        if (selected is null || observation is null)
        {
            _stableSince = null;
        }
        else
        {
            _everSelected = true;
            if (Follow(selected, observation, desktopCount, monitors, now) is { } done)
            {
                return done;
            }
        }

        if (time.GetElapsedTime(_startedAt, now) < Limit)
        {
            return null;
        }
        if (_stableSince is not null)
        {
            return _stableUncertain && _saved.Desktop >= 1 ? StartupAppState.PlacedWithoutDesktop : StartupAppState.Placed;
        }
        return _everSelected ? StartupAppState.NotKept : StartupAppState.WindowNotFound;
    }

    private bool IsMine(AppWindow window) => string.Equals(window.ExeFileName, ExeFileName, StringComparison.OrdinalIgnoreCase);

    private HashSet<nint> EligibleFrameless(List<AppWindow> candidates, long now)
    {
        HashSet<nint> frameless = [.. candidates.Where(w => !w.HasFrame).Select(w => w.Hwnd)];
        foreach (nint gone in _framelessFirstSeen.Keys.Where(h => !frameless.Contains(h)).ToArray())
        {
            _framelessFirstSeen.Remove(gone);
        }
        foreach (nint hwnd in frameless)
        {
            _framelessFirstSeen.TryAdd(hwnd, now);
        }
        frameless.RemoveWhere(h => time.GetElapsedTime(_framelessFirstSeen[h], now) < FramelessDelay);
        return frameless;
    }

    private StartupAppState? Follow(
        AppWindow window, WindowObservation observation, int desktopCount, IReadOnlyList<MonitorInfo> monitors, long now)
    {
        (WindowPlacement target, bool desktopSkipped) = PlacementRules.Resolve(_saved, desktopCount, monitors);
        bool boundsMatch = PlacementRules.BoundsAndStateMatch(observation, target);
        if (boundsMatch && PlacementRules.DesktopMatches(observation, target))
        {
            _stableSince ??= now;
            _stableUncertain = desktopSkipped;
            TimeSpan required = !window.HasFrame || desktopSkipped ? StableForUncertain : StableFor;
            if (time.GetElapsedTime(_stableSince.Value, now) < required)
            {
                return null;
            }
            return desktopSkipped ? StartupAppState.PlacedWithoutDesktop : StartupAppState.Placed;
        }

        _stableSince = null;
        if (_lastApply is { } last && time.GetElapsedTime(last, now) < ApplyInterval)
        {
            return null;
        }
        if (_applyCount >= MaxApplyCount)
        {
            return boundsMatch ? StartupAppState.PlacedWithoutDesktop : StartupAppState.NotKept;
        }
        _applyCount++;
        _lastApply = now;
        return placer.Apply(window.Hwnd, observation, target) == PlacementApplyResult.AccessDenied
            ? StartupAppState.AccessDenied
            : null;
    }
}
