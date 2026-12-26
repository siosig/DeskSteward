using Serilog.Events;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Services.Abstractions.DesktopPins;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.DesktopPins;

using Timer = System.Threading.Timer;

/// <summary>
/// Startup and serialization of desktop pin rules. Public methods only update flags and start the timer;
/// COM, file and process operations are performed on the timer thread (so as not to block the UI thread).
/// </summary>
public sealed class DesktopPinService : IDisposable
{
    private const int InitialDelayMs = 100;
    private const int DisposeWaitMs = 500;
    private static readonly int[] RetryDelaysMs = [200, 400];

    private readonly IDesktopPinShell _shell;
    private readonly DesktopPinRecordStore _store;
    private readonly DesktopPinEngine _engine;
    private readonly Func<(nint Hwnd, string ProcessName)> _foregroundProvider;
    private readonly Func<IReadOnlyList<(nint Hwnd, string ProcessName)>> _windowsProvider;
    private readonly Timer _timer;
    private readonly Timer _sweepTimer;
    private readonly Lock _gate = new();

    // The following are protected by _gate.
    private DesktopPinRuleSet _rules = DesktopPinRuleSet.Empty;
    private PendingWork _pending;
    private bool _releaseRemaining;
    private int _attempt;
    private int _generation;
    private bool _running;
    private bool _rerun;
    private bool _disposed;

    // Touched only by the worker.
    private Type? _lastErrorType;

    private readonly TimeProvider _timeProvider;

    public DesktopPinService(
        IDesktopPinShell shell,
        DesktopPinRecordStore store,
        Func<(nint Hwnd, string ProcessName)> foregroundProvider,
        Func<IReadOnlyList<(nint Hwnd, string ProcessName)>>? windowsProvider = null,
        TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _shell = shell;
        _store = store;
        _engine = new DesktopPinEngine(shell, store);
        _foregroundProvider = foregroundProvider;
        _windowsProvider = windowsProvider ?? (static () => []);
        _timer = new Timer(OnForegroundTimer, null, Timeout.Infinite, Timeout.Infinite);
        _sweepTimer = new Timer(OnSweepTimer, null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Interval for retrying apps not yet applied.</summary>
    public DesktopPinBackoff SweepBackoff { get; init; } = new(100, 10 * 60 * 1000);

    /// <summary>The application status changed. Raised on a worker thread.</summary>
    public event Action? StatusChanged;

    public DesktopPinStatusSnapshot Status => _engine.Status;

    /// <summary>True while the last release run left records that could not be removed.</summary>
    public bool HasPendingRelease
    {
        get
        {
            lock (_gate)
            {
                return _releaseRemaining;
            }
        }
    }

    public void Start(IReadOnlyList<DesktopPinRule> rules) => SetRules(rules, load: true);

    public void UpdateRules(IReadOnlyList<DesktopPinRule> rules) => SetRules(rules, load: false);

    public void NotifyForegroundChanged()
    {
        lock (_gate)
        {
            if (_disposed || (!_rules.HasEnabledRules && !_releaseRemaining))
            {
                return;
            }
            _attempt = 0;
            _generation++;
            Schedule(InitialDelayMs);
        }
    }

    public void RequestProbe()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            _pending.Probe = true;
            Schedule(0);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
        }

        // If a running callback does not finish in time, releasing is left to process termination.
        // In that case the timer signals the WaitHandle later, so it is not disposed.
        ManualResetEvent stopped = new(false);
        ManualResetEvent sweepStopped = new(false);
        bool disposing = _timer.Dispose(stopped) & _sweepTimer.Dispose(sweepStopped);
        // One handle at a time: this runs on an STA thread, where WaitAll is not supported.
        long started = _timeProvider.GetTimestamp();
        if (disposing
            && stopped.WaitOne(DisposeWaitMs)
            && sweepStopped.WaitOne(Remaining(started)))
        {
            stopped.Dispose();
            sweepStopped.Dispose();
            _shell.Dispose();
        }
    }

    private int Remaining(long started) =>
        (int)Math.Max(0, DisposeWaitMs - _timeProvider.GetElapsedTime(started).TotalMilliseconds);

    private void SetRules(IReadOnlyList<DesktopPinRule> rules, bool load)
    {
        var set = DesktopPinRuleSet.Create(rules);
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            if (set.EnabledNames.Any(name => !_rules.IsEnabled(name)))
            {
                SweepBackoff.Reset();
                _sweepTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _pending.BackoffRestart = true;
                _pending.BackoffTick = false;
            }
            _rules = set;
            _pending.Load |= load;
            _pending.Release = true;
            _pending.Sweep = true;
            _attempt = 0;
            _generation++;
            Schedule(0);
        }
    }

    // Call while holding _gate.
    private void Schedule(int delayMs) => _timer.Change(delayMs, Timeout.Infinite);

    private void OnForegroundTimer(object? state)
    {
        lock (_gate)
        {
            _pending.Foreground = true;
        }
        Run();
    }

    private void OnSweepTimer(object? state)
    {
        lock (_gate)
        {
            _pending.BackoffTick = true;
        }
        Run();
    }

    private void Run()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            if (_running)
            {
                _rerun = true;
                return;
            }
            _running = true;
        }

        try
        {
            Execute();
            _lastErrorType = null;
        }
        catch (Exception ex)
        {
            if (_lastErrorType != ex.GetType())
            {
                _lastErrorType = ex.GetType();
                FeatureLog.DesktopPin.Error(ex, "desktop pin worker failed");
            }
        }
        finally
        {
            lock (_gate)
            {
                _running = false;
                if (_rerun && !_disposed)
                {
                    _rerun = false;
                    Schedule(0);
                }
            }
        }
    }

    private void Execute()
    {
        PendingWork work;
        DesktopPinRuleSet rules;
        int attempt;
        int generation;
        lock (_gate)
        {
            work = _pending;
            _pending = default;
            work.Release |= _releaseRemaining;
            rules = _rules;
            attempt = _attempt;
            generation = _generation;
        }

        long started = _timeProvider.GetTimestamp();
        DesktopPinStatusSnapshot before = _engine.Status;

        if (work.Load)
        {
            _store.Load();
        }
        if (work.Probe)
        {
            _engine.Probe();
        }
        if (work.Release)
        {
            bool remaining = _engine.ReleaseOrphans(rules);
            lock (_gate)
            {
                _releaseRemaining = remaining;
            }
        }
        if (rules.HasEnabledRules)
        {
            if (work.Sweep)
            {
                _engine.ApplyToWindows(rules, _windowsProvider());
            }
            else if (work.BackoffTick)
            {
                ApplyToUnapplied(rules);
            }

            if (work.Foreground)
            {
                EvaluateForeground(rules, attempt, generation);
            }

            if (work.BackoffRestart || work.BackoffTick)
            {
                ScheduleBackoff(rules);
            }
        }

        if (!ReferenceEquals(before, _engine.Status))
        {
            StatusChanged?.Invoke();
        }

        if (FeatureLog.DesktopPin.IsEnabled(LogEventLevel.Debug))
        {
            FeatureLog.DesktopPin.Debug("worker run: {ElapsedMs} ms", _timeProvider.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private void EvaluateForeground(DesktopPinRuleSet rules, int attempt, int generation)
    {
        (nint hwnd, string processName) = _foregroundProvider();
        bool isFinalAttempt = attempt >= RetryDelaysMs.Length;
        if (_engine.EvaluateForeground(rules, hwnd, processName, isFinalAttempt) != DesktopPinOutcome.RetryLater)
        {
            return;
        }

        lock (_gate)
        {
            // If a new notification arrived during execution, do not overwrite its schedule.
            if (!_disposed && generation == _generation && !isFinalAttempt)
            {
                _attempt = attempt + 1;
                Schedule(RetryDelaysMs[attempt]);
            }
        }
    }

    private HashSet<string> UnappliedNames(DesktopPinRuleSet rules)
    {
        DesktopPinStatusSnapshot status = _engine.Status;
        return status.Availability == DesktopPinAvailability.Unsupported
            ? []
            : rules.EnabledNames
                .Where(name => status.GetRuleStatus(name).State != DesktopPinRuleState.Applied)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private void ApplyToUnapplied(DesktopPinRuleSet rules)
    {
        HashSet<string> unapplied = UnappliedNames(rules);
        if (unapplied.Count == 0)
        {
            return;
        }

        _engine.ApplyToWindows(
            rules,
            [.. _windowsProvider().Where(w => unapplied.Contains(CppTrim.StripExeAndTrim(w.ProcessName)))]);
    }

    private void ScheduleBackoff(DesktopPinRuleSet rules)
    {
        if (UnappliedNames(rules).Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            // If a new app was added during execution, the next run schedules from the initial interval.
            if (!_disposed && !_pending.BackoffRestart && SweepBackoff.TryNext(out int delayMs))
            {
                _sweepTimer.Change(delayMs, Timeout.Infinite);
            }
        }
    }

    // Work to be done in the next run. Take a copy inside _gate and reset to default.
    private record struct PendingWork
    {
        public bool Load, Probe, Release, Sweep, Foreground, BackoffRestart, BackoffTick;
    }
}
