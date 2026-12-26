using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Hotkeys.Services;

public sealed class CommandSequenceRunnerTests
{
    private readonly List<string> _log = [];
    private readonly ManualTimeProvider _time = new();
    private readonly HotkeyCommandExecutor _executor;
    private readonly CommandSequenceRunner _runner;

    public CommandSequenceRunnerTests()
    {
        _executor = new HotkeyCommandExecutor(_log);
        _runner = new CommandSequenceRunner(_executor, _time, action => action());
    }

    private static SequenceAction Sequence(int intervalMs, params int[] ids) =>
        new([.. ids.Select(id => new CommandAction(id, string.Empty))], intervalMs);

    private void Elapse(int milliseconds) => _time.Advance(TimeSpan.FromMilliseconds(milliseconds));

    private static string[] Executed(params int[] ids) => [.. ids.Select(id => $"Executor.Execute({id},)")];

    [Fact]
    public void Start_RunsFirstImmediatelyThenOneStepPerInterval()
    {
        Assert.True(_runner.Start(Sequence(100, 1, 2, 3)));
        Assert.Equal(Executed(1), _log);

        Elapse(100);
        Elapse(100);
        Elapse(100);

        Assert.Equal(Executed(1, 2, 3), _log);
    }

    [Fact]
    public void FailedStep_ContinuesWithRemaining()
    {
        _executor.Results[1] = CommandError.ApiCallFailed;

        _runner.Start(Sequence(100, 1, 2));
        Elapse(100);

        Assert.Equal(Executed(1, 2), _log);
    }

    [Fact]
    public void SameContentWhileRunning_IsRejected_AndAllowedAfterCompletion()
    {
        Assert.True(_runner.Start(Sequence(100, 1, 2)));
        Assert.False(_runner.Start(Sequence(100, 1, 2)));

        Elapse(100);

        Assert.True(_runner.Start(Sequence(100, 1, 2)));
    }

    [Fact]
    public void DifferentSequences_RunConcurrently()
    {
        _runner.Start(Sequence(100, 1, 2));
        _runner.Start(Sequence(100, 3, 4));

        Elapse(100);

        Assert.Equal(Executed(1, 3, 2, 4), _log);
    }

    [Fact]
    public void CancelAll_DropsRemaining()
    {
        _runner.Start(Sequence(100, 1, 2));

        _runner.CancelAll();
        Elapse(100);

        Assert.Equal(Executed(1), _log);
    }

    [Fact]
    public void ReentrantStartDuringExecution_IsRejected()
    {
        bool? reentered = null;
        _executor.OnExecute = _ => reentered ??= _runner.Start(Sequence(100, 1, 2));

        _runner.Start(Sequence(100, 1, 2));

        Assert.False(reentered);
        Assert.Equal(Executed(1), _log);
    }

    [Fact]
    public void CancelAllDuringExecution_DropsRemaining()
    {
        _executor.OnExecute = _ => _runner.CancelAll();

        _runner.Start(Sequence(100, 1, 2));
        Elapse(100);

        Assert.Equal(Executed(1), _log);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    public void Interval_IsNotShortened(int intervalMs)
    {
        _runner.Start(Sequence(intervalMs, 1, 2));

        Elapse(intervalMs - 1);
        Assert.Equal(Executed(1), _log);

        Elapse(1);
        Assert.Equal(Executed(1, 2), _log);
    }

    [Fact]
    public void EarlyTimerCallback_IsRescheduled()
    {
        _runner.Start(Sequence(100, 1, 2));

        _time.FireTimersEarly();
        Assert.Equal(Executed(1), _log);

        Elapse(100);
        Assert.Equal(Executed(1, 2), _log);
    }

    [Fact]
    public void ZeroInterval_StillRunsInOrder()
    {
        _runner.Start(Sequence(0, 1, 2, 3));

        Elapse(0);
        Elapse(0);

        Assert.Equal(Executed(1, 2, 3), _log);
    }
}
