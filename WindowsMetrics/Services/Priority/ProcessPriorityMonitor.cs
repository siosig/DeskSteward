using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Abstractions.Priority;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Priority;

/// <summary>
/// Engine that periodically monitors process priority and affinity.
/// </summary>
/// <remarks>
/// A timer callback can start again before the previous evaluation finishes, so
/// <see cref="_tickInProgress"/> guards reentrancy (not adversely affecting other processes comes first).
/// </remarks>
public sealed class ProcessPriorityMonitor : IDisposable
{
    // Identifies rules by value. ProcessPriorityRule is mutable, so the hash reflects the values at registration.
    private sealed class RuleValueComparer : IEqualityComparer<ProcessPriorityRule>
    {
        public static readonly RuleValueComparer Instance = new();

        public bool Equals(ProcessPriorityRule? x, ProcessPriorityRule? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }
            if (x is null || y is null)
            {
                return false;
            }
            return x.ProcessName == y.ProcessName
                && x.TargetPriority == y.TargetPriority
                && x.MaxBackoffExponent == y.MaxBackoffExponent
                && x.IsEnabled == y.IsEnabled
                && x.UseECoreOnly == y.UseECoreOnly;
        }

        public int GetHashCode(ProcessPriorityRule obj) =>
            HashCode.Combine(obj.ProcessName, obj.TargetPriority, obj.MaxBackoffExponent, obj.IsEnabled, obj.UseECoreOnly);
    }

    private readonly IProcessPriorityService _service;
    private readonly IECoreCpuInfo _cpu;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _lock = new();
    private readonly Dictionary<ProcessPriorityRule, RuleRuntimeState> _runtimeStates = [with(RuleValueComparer.Instance)];
    private readonly HashSet<Type> _loggedTickErrors = [];
    private int _pollingIntervalSeconds = 1;
    private ITimer? _timer;
    private volatile bool _running;
    private int _tickInProgress; // 0 = idle, 1 = in progress
    private bool _disposed;

    public ProcessPriorityMonitor(IProcessPriorityService service, IECoreCpuInfo cpu, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(cpu);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _service = service;
        _cpu = cpu;
        _timeProvider = timeProvider;
    }

    /// <summary>Number of RuleRuntimeState currently managed (for tests).</summary>
    public int RuntimeStatesCount
    {
        get { lock (_lock) { return _runtimeStates.Count; } }
    }

    public int PollingIntervalSeconds
    {
        get { lock (_lock) { return _pollingIntervalSeconds; } }
    }

    public void Start(IReadOnlyList<ProcessPriorityRule> rules, int pollingIntervalSeconds)
    {
        Stop();

        lock (_lock)
        {
            _pollingIntervalSeconds = Math.Clamp(pollingIntervalSeconds, 1, 1800);
        }
        SyncRuleStates(rules);

        lock (_lock)
        {
            StartTimerUnlocked();
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            StopTimerUnlocked();
        }
    }

    public void UpdateRules(IReadOnlyList<ProcessPriorityRule> rules)
    {
        SyncRuleStates(rules);

        bool needStart;
        lock (_lock)
        {
            needStart = !_running && rules.Any(r => r.IsValid() && r.IsEnabled);
        }
        if (needStart)
        {
            lock (_lock)
            {
                StartTimerUnlocked();
            }
        }
    }

    public void UpdatePollingInterval(int pollingIntervalSeconds)
    {
        int newInterval = Math.Clamp(pollingIntervalSeconds, 1, 1800);
        bool restart;
        lock (_lock)
        {
            if (newInterval == _pollingIntervalSeconds)
            {
                return;
            }
            _pollingIntervalSeconds = newInterval;
            foreach (RuleRuntimeState state in _runtimeStates.Values)
            {
                state.UpdatePollingInterval(newInterval);
            }
            restart = _running;
            if (restart)
            {
                StopTimerUnlocked();
            }
        }
        if (restart)
        {
            lock (_lock)
            {
                StartTimerUnlocked();
            }
        }
    }

    /// <summary>Evaluates a single rule (exposed for tests). The state is created and owned by the caller.</summary>
    public void EvaluateRule(ProcessPriorityRule rule, RuleRuntimeState state)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(state);

        TimeSpan now = Now;

        if (!rule.IsValid() || !rule.IsEnabled)
        {
            state.ResetAfterSkipOrError(now, MonitorResult.Skipped);
            return;
        }

        string processName = rule.NormalizedProcessName();
        var targetClass = PriorityLevelMapping.ToProcessPriorityClass(rule.TargetPriority);

        IReadOnlyList<ProcessPriorityEntry> processes;
        try
        {
            processes = _service.GetProcessPriorities(processName);
        }
        catch
        {
            state.ResetAfterSkipOrError(now, MonitorResult.Failed);
            return;
        }

        if (processes.Count == 0)
        {
            state.ResetAfterSkipOrError(now, MonitorResult.Skipped);
            return;
        }

        bool anyChanged = false;
        bool anyFailed = false;
        bool applyAffinity = rule.UseECoreOnly && _cpu.HasECores;
        nint eCoreMask = applyAffinity ? _cpu.ECoreMask : 0;

        foreach (ProcessPriorityEntry entry in processes)
        {
            if (entry.CurrentPriorityClass != targetClass)
            {
                if (_service.SetPriority(entry.ProcessId, targetClass))
                {
                    anyChanged = true;
                }
                else
                {
                    anyFailed = true;
                }
            }

            if (applyAffinity)
            {
                nint? current = _service.GetAffinity(entry.ProcessId);
                if (current is null)
                {
                    anyFailed = true;
                }
                else if (current.Value != eCoreMask)
                {
                    if (_service.SetAffinity(entry.ProcessId, eCoreMask))
                    {
                        anyChanged = true;
                    }
                    else
                    {
                        anyFailed = true;
                    }
                }
            }
        }

        if (anyFailed)
        {
            state.ResetAfterSkipOrError(now, MonitorResult.Failed);
        }
        else if (anyChanged)
        {
            state.ResetAfterChange(now);
        }
        else
        {
            state.BackoffIncrease(now);
        }
    }

    // Monotonic time unaffected by system clock changes (NTP correction, daylight saving time).
    private TimeSpan Now => _timeProvider.GetElapsedTime(0, _timeProvider.GetTimestamp());

    private void SyncRuleStates(IReadOnlyList<ProcessPriorityRule> rules)
    {
        lock (_lock)
        {
            List<ProcessPriorityRule> toRemove = [.. _runtimeStates.Keys.Where(existing => !rules.Contains(existing, RuleValueComparer.Instance))];
            foreach (ProcessPriorityRule key in toRemove)
            {
                _runtimeStates.Remove(key);
            }

            foreach (ProcessPriorityRule rule in rules)
            {
                if (!_runtimeStates.ContainsKey(rule))
                {
                    _runtimeStates[rule] = new RuleRuntimeState(rule, _pollingIntervalSeconds, Now);
                }
            }
        }
    }

    private void StartTimerUnlocked()
    {
        if (_running)
        {
            return;
        }
        _running = true;
        var period = TimeSpan.FromSeconds(_pollingIntervalSeconds);
        _timer = _timeProvider.CreateTimer(OnTimerTick, null, period, period);
    }

    private void StopTimerUnlocked()
    {
        if (!_running)
        {
            return;
        }
        _running = false;
        _timer?.Dispose();
        _timer = null;
    }

    // An unhandled exception on a thread pool thread would end the process.
    private void OnTimerTick(object? state)
    {
        try
        {
            EvaluateDueRules();
        }
        catch (Exception ex)
        {
            bool first;
            lock (_lock)
            {
                first = _loggedTickErrors.Add(ex.GetType());
            }
            if (first)
            {
                FeatureLog.Priority.Error(ex, "Priority monitoring failed");
            }
        }
    }

    private void EvaluateDueRules()
    {
        if (!_running)
        {
            return;
        }
        if (Interlocked.CompareExchange(ref _tickInProgress, 1, 0) != 0)
        {
            return; // The previous evaluation has not finished
        }

        try
        {
            List<KeyValuePair<ProcessPriorityRule, RuleRuntimeState>> snapshot;
            lock (_lock)
            {
                snapshot = [.. _runtimeStates];
            }

            TimeSpan now = Now;
            foreach ((ProcessPriorityRule rule, RuleRuntimeState ruleState) in snapshot)
            {
                if (!_running)
                {
                    break;
                }
                if (!ruleState.IsDue(now))
                {
                    continue;
                }
                try
                {
                    EvaluateRule(rule, ruleState);
                }
                catch
                {
                    ruleState.ResetAfterSkipOrError(now, MonitorResult.Failed);
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _tickInProgress, 0);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        Stop();
    }
}
