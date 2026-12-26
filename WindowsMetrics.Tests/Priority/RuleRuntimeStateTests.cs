using WindowsMetrics.Models.Priority;

namespace WindowsMetrics.Tests.Priority;

public sealed class RuleRuntimeStateTests
{
    private static readonly TimeSpan Start = TimeSpan.FromMinutes(1);

    private static ProcessPriorityRule MakeRule(int maxBackoff = 6) => new()
    {
        ProcessName = "chrome",
        TargetPriority = PriorityLevel.BelowNormal,
        MaxBackoffExponent = maxBackoff,
        IsEnabled = true,
        UseECoreOnly = false,
    };

    [Fact]
    public void InitiallyDueAndExponentZero()
    {
        RuleRuntimeState state = new(MakeRule(), 1, Start);

        Assert.Equal(0, state.CurrentExponent);
        Assert.True(state.IsDue(Start));
        Assert.Null(state.LastResult);
    }

    [Fact]
    public void BackoffIncreaseUpToMax()
    {
        RuleRuntimeState state = new(MakeRule(3), 1, Start);
        TimeSpan now = Start;

        for (int i = 0; i < 10; i++)
        {
            state.BackoffIncrease(now);
        }

        Assert.Equal(3, state.CurrentExponent);
        Assert.Equal(MonitorResult.Skipped, state.LastResult);
    }

    [Fact]
    public void ResetAfterChangeReturnsToZero()
    {
        RuleRuntimeState state = new(MakeRule(3), 1, Start);
        TimeSpan now = Start;

        state.BackoffIncrease(now);
        state.BackoffIncrease(now);
        state.ResetAfterChange(now);

        Assert.Equal(0, state.CurrentExponent);
        Assert.Equal(MonitorResult.Success, state.LastResult);
    }

    [Fact]
    public void ResetAfterFailedKeepsResult()
    {
        RuleRuntimeState state = new(MakeRule(), 1, Start);
        TimeSpan now = Start;

        state.ResetAfterSkipOrError(now, MonitorResult.Failed);

        Assert.Equal(0, state.CurrentExponent);
        Assert.Equal(MonitorResult.Failed, state.LastResult);
    }

    [Fact]
    public void IntervalDoublesWithExponent()
    {
        RuleRuntimeState state = new(MakeRule(), 1, Start);
        TimeSpan now = Start;

        Assert.Equal(1, state.CurrentIntervalSeconds);
        state.BackoffIncrease(now);
        Assert.Equal(2, state.CurrentIntervalSeconds);
        state.BackoffIncrease(now);
        Assert.Equal(4, state.CurrentIntervalSeconds);
    }

    [Fact]
    public void ResetMakesRuleDueAtGivenTime()
    {
        RuleRuntimeState state = new(MakeRule(), 1, Start);
        state.BackoffIncrease(Start);
        TimeSpan later = Start + TimeSpan.FromMilliseconds(500);
        Assert.False(state.IsDue(later));

        state.Reset(later);

        Assert.True(state.IsDue(later));
        Assert.Equal(0, state.CurrentExponent);
        Assert.Null(state.LastResult);
    }

    [Fact]
    public void UpdatePollingIntervalChangesEffectiveInterval()
    {
        RuleRuntimeState state = new(MakeRule(), 1, Start);

        Assert.Equal(1, state.CurrentIntervalSeconds);
        state.UpdatePollingInterval(5);
        Assert.Equal(5, state.CurrentIntervalSeconds);
    }
}
