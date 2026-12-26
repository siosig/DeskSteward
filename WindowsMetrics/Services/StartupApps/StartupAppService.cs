using System.IO;
using Serilog.Events;
using WindowsMetrics.Models.Screens;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.Screens;
using WindowsMetrics.Services.Abstractions.StartupApps;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.StartupApps;

/// <summary>
/// Launching and placement of startup apps, and retention of the results. <see cref="Start"/> only schedules the timer;
/// process and window operations are performed on the timer thread (so as not to block the UI thread).
/// </summary>
public sealed class StartupAppService(
    IStartupAppLauncher launcher, IAppWindowPlacer placer, IDisplayInfo displays, TimeProvider timeProvider) : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly List<StartupAppJob> _jobs = [];
    private volatile StartupAppStatusSnapshot _status = StartupAppStatusSnapshot.Empty;
    private volatile bool _disposed;
    private bool _started;
    private StartupApp[]? _pendingLaunch;
    private ITimer? _timer;
    private Type? _lastTimerFailure;

    /// <summary>Notifies that the state of an item changed. Raised on a worker thread.</summary>
    public event Action? StatusChanged;

    /// <summary>Immutable copy of the results per item.</summary>
    public StartupAppStatusSnapshot Status => _status;

    /// <summary>Schedules launching of enabled items. Call only once at application startup.</summary>
    public void Start(IReadOnlyList<StartupApp> apps)
    {
        if (_started || _disposed)
        {
            return;
        }
        _started = true;

        StartupApp[] targets = [.. apps.Where(a => a.IsEnabled).Select(a => a.Clone())];
        if (targets.Length == 0)
        {
            return;
        }
        _pendingLaunch = targets;
        // Set the due time after assigning, so that the callback can reference _timer.
        _timer = timeProvider.CreateTimer(_ => OnTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Reads the current placement of the target window of a running app. Does not throw.</summary>
    public Task<PlacementCapture> CaptureAsync(string exePath) => Task.Run(() => Capture(exePath));

    public void Dispose()
    {
        _disposed = true;
        DisposeTimer();
    }

    private void DisposeTimer() => Interlocked.Exchange(ref _timer, null)?.Dispose();

    // The timer is one-shot, so calls do not overlap.
    // An unhandled exception on a thread pool thread would end the process, so nothing escapes this entry.
    private void OnTimer()
    {
        try
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                RunPass();
            }
            finally
            {
                ScheduleNext();
            }
        }
        catch (Exception ex)
        {
            // A repeating failure is recorded only once.
            if (_lastTimerFailure != ex.GetType())
            {
                _lastTimerFailure = ex.GetType();
                FeatureLog.StartupApp.Error(ex, "startup apps timer failed");
            }
        }
    }

    private void RunPass()
    {
        if (Interlocked.Exchange(ref _pendingLaunch, null) is { } apps)
        {
            LaunchAll(apps);
        }
        else
        {
            Poll();
        }
    }

    private void ScheduleNext()
    {
        if (_jobs.Count > 0 && !_disposed)
        {
            _timer?.Change(PollInterval, Timeout.InfiniteTimeSpan);
            return;
        }
        DisposeTimer();
        if (!_disposed)
        {
            FeatureLog.StartupApp.Information("startup apps finished");
        }
    }

    private void LaunchAll(IReadOnlyList<StartupApp> apps)
    {
        foreach (StartupApp app in apps)
        {
            if (_disposed)
            {
                return;
            }
            LaunchItem(app);
        }
    }

    private void LaunchItem(StartupApp app)
    {
        try
        {
            StartupAppState state = LaunchIfNotRunning(app);
            if (state == StartupAppState.Waiting)
            {
                _jobs.Add(new StartupAppJob(app, placer, timeProvider));
            }
            SetState(app.ExeFileName(), state);
        }
        catch (Exception ex)
        {
            FeatureLog.StartupApp.Error(ex, "startup app launch failed: {ExeFileName}", app.ExeFileName());
            SetState(app.ExeFileName(), StartupAppState.LaunchFailed);
        }
    }

    // Items with a placement wait for a window whether already running or being launched.
    private StartupAppState LaunchIfNotRunning(StartupApp app)
    {
        if (launcher.IsRunning(app.ExePath))
        {
            return app.Placement is null ? StartupAppState.AlreadyRunning : StartupAppState.Waiting;
        }
        return launcher.Launch(app.ExePath, app.Arguments) switch
        {
            StartupLaunchResult.Started => app.Placement is null ? StartupAppState.Launched : StartupAppState.Waiting,
            StartupLaunchResult.FileNotFound => StartupAppState.FileNotFound,
            StartupLaunchResult.ElevationRequired => StartupAppState.ElevationRequired,
            _ => StartupAppState.LaunchFailed,
        };
    }

    private void Poll()
    {
        (IReadOnlyList<AppWindow> windows, int desktopCount, IReadOnlyList<MonitorInfo> monitors) = ReadEnvironment();
        FeatureLog.StartupApp.Debug("startup apps tick: remaining={Remaining}", _jobs.Count);

        foreach (StartupAppJob job in _jobs.ToArray())
        {
            if (_disposed)
            {
                return;
            }
            if (TickJob(job, windows, desktopCount, monitors) is { } state)
            {
                _jobs.Remove(job);
                SetState(job.ExeFileName, state);
            }
        }
    }

    // On a pass where reading fails, use an empty result and continue the time limit check for each item.
    private (IReadOnlyList<AppWindow> Windows, int DesktopCount, IReadOnlyList<MonitorInfo> Monitors) ReadEnvironment()
    {
        try
        {
            IReadOnlyList<AppWindow> windows = placer.GetAppWindows();
            return _jobs.Exists(j => j.HasCandidate(windows))
                ? (windows, placer.GetDesktopCount(), displays.GetMonitors())
                : (windows, 0, []);
        }
        catch (Exception ex)
        {
            FeatureLog.StartupApp.Error(ex, "startup apps: failed to read windows or monitors");
            return ([], 0, []);
        }
    }

    private static StartupAppState? TickJob(
        StartupAppJob job, IReadOnlyList<AppWindow> windows, int desktopCount, IReadOnlyList<MonitorInfo> monitors)
    {
        try
        {
            return job.Tick(windows, desktopCount, monitors);
        }
        catch (Exception ex)
        {
            FeatureLog.StartupApp.Error(ex, "startup app placement failed: {ExeFileName}", job.ExeFileName);
            return StartupAppState.NotKept;
        }
    }

    private PlacementCapture Capture(string exePath)
    {
        try
        {
            string name = Path.GetFileName(exePath);
            List<AppWindow> candidates =
                [.. placer.GetAppWindows().Where(w => string.Equals(w.ExeFileName, name, StringComparison.OrdinalIgnoreCase))];
            HashSet<nint> frameless = [.. candidates.Where(w => !w.HasFrame).Select(w => w.Hwnd)];
            if (WindowSelector.Select(candidates, 0, frameless) is not { } window)
            {
                return new PlacementCapture(
                    null, launcher.IsRunning(exePath) ? PlacementCaptureError.WindowNotFound : PlacementCaptureError.NotRunning);
            }
            return placer.Observe(window.Hwnd) is { } observation
                ? new PlacementCapture(PlacementRules.ToPlacement(observation), PlacementCaptureError.None)
                : new PlacementCapture(null, PlacementCaptureError.ReadFailed);
        }
        catch (Exception ex)
        {
            FeatureLog.StartupApp.Error(ex, "startup app capture failed: {ExeFileName}", Path.GetFileName(exePath));
            return new PlacementCapture(null, PlacementCaptureError.ReadFailed);
        }
    }

    private void SetState(string exeFileName, StartupAppState state)
    {
        if (_status.GetState(exeFileName) == state)
        {
            return;
        }
        _status = _status.With(exeFileName, state);
        LogState(exeFileName, state);
        StatusChanged?.Invoke();
    }

    private static void LogState(string exeFileName, StartupAppState state)
    {
        if (state == StartupAppState.Waiting)
        {
            return;
        }
        LogEventLevel level = StartupAppText.IsFailure(state) ? LogEventLevel.Warning : LogEventLevel.Information;
        FeatureLog.StartupApp.Write(level, "startup app {ExeFileName}: {State}", exeFileName, state);
    }
}
