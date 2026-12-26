namespace WindowsMetrics.Models.Priority;

public enum MonitorResult
{
    None,
    Success,
    Skipped,
    Failed,
}

public sealed class RuleRuntimeState
{
    private readonly ProcessPriorityRule _rule;

    // `now` is a monotonically increasing time; later calls must use the same basis.
    public RuleRuntimeState(ProcessPriorityRule rule, int pollingIntervalSeconds, TimeSpan now)
    {
        ArgumentNullException.ThrowIfNull(rule);
        _rule = rule;
        CurrentIntervalSeconds = Math.Max(1, pollingIntervalSeconds);
        Reset(now);
    }

    public int CurrentExponent { get; private set; }

    public int CurrentIntervalSeconds { get => field * (1 << CurrentExponent); private set; }

    public TimeSpan NextCheckTime { get; private set; }

    public MonitorResult? LastResult { get; private set; }

    public bool IsDue(TimeSpan now) => now >= NextCheckTime;

    public void UpdatePollingInterval(int pollingIntervalSeconds) => CurrentIntervalSeconds = Math.Max(1, pollingIntervalSeconds);

    public void BackoffIncrease(TimeSpan now)
    {
        LastResult = MonitorResult.Skipped;
        int maxExponent = _rule.ValidatedMaxBackoffExponent();
        CurrentExponent = Math.Min(CurrentExponent + 1, maxExponent);
        NextCheckTime = now + TimeSpan.FromSeconds(CurrentIntervalSeconds);
    }

    public void ResetAfterChange(TimeSpan now)
    {
        LastResult = MonitorResult.Success;
        CurrentExponent = 0;
        NextCheckTime = now + TimeSpan.FromSeconds(CurrentIntervalSeconds);
    }

    public void ResetAfterSkipOrError(TimeSpan now, MonitorResult result)
    {
        LastResult = result;
        CurrentExponent = 0;
        NextCheckTime = now + TimeSpan.FromSeconds(CurrentIntervalSeconds);
    }

    public void Reset(TimeSpan now)
    {
        CurrentExponent = 0;
        LastResult = null;
        NextCheckTime = now;
    }
}
