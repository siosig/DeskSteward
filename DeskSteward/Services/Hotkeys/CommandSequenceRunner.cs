using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;
using DeskSteward.Services.Diagnostics;

namespace DeskSteward.Services.Hotkeys;

using ICommandExecutor = DeskSteward.Services.Abstractions.Hotkeys.ICommandExecutor;

/// <summary>Runs internal commands in order at intervals. Public members are called from the feature thread.</summary>
public sealed class CommandSequenceRunner(
    ICommandExecutor executor,
    TimeProvider timeProvider,
    Action<Action> post)
{
    // Only the feature thread touches this, so no lock is used.
    private readonly List<Run> _runs = [];

    /// <summary>Runs the first one immediately and schedules the rest. Does nothing and returns false if the same sequence is running.</summary>
    public bool Start(SequenceAction sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        if (_runs.Exists(run => run.Sequence.HasSameContent(sequence)))
        {
            FeatureLog.Hotkey.Information("command sequence already running, ignored: steps={Count}", sequence.Steps.Count);
            return false;
        }

        // Added before execution so that it is not started twice even if a command processes messages and reenters.
        var newRun = new Run(sequence);
        newRun.Timer = timeProvider.CreateTimer(
            _ => post(() => OnElapsed(newRun)), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _runs.Add(newRun);
        ExecuteNext(newRun);
        return true;
    }

    /// <summary>Cancels all remaining commands of running sequences.</summary>
    public void CancelAll()
    {
        foreach (Run run in _runs)
        {
            run.Dispose();
        }

        _runs.Clear();
    }

    private void ExecuteNext(Run run)
    {
        CommandAction step = run.Sequence.Steps[run.NextIndex];
        int number = ++run.NextIndex;
        int total = run.Sequence.Steps.Count;

        if (executor.Execute(step.Id, step.Args) is { } error)
        {
            FeatureLog.Hotkey.Warning("sequence command failed: {Number}/{Total} cmd={Cmd} err={Error}", number, total, step.Id, error);
        }

        // If CancelAll was called during execution, end here.
        if (!_runs.Contains(run))
        {
            return;
        }

        if (run.NextIndex >= total)
        {
            _runs.Remove(run);
            run.Dispose();
            return;
        }

        run.CompletedAt = timeProvider.GetTimestamp();
        run.Timer!.Change(TimeSpan.FromMilliseconds(run.Sequence.IntervalMs), Timeout.InfiniteTimeSpan);
    }

    private void OnElapsed(Run run)
    {
        // Discard notifications that arrive after cancellation.
        if (!_runs.Contains(run))
        {
            return;
        }

        TimeSpan remaining = TimeSpan.FromMilliseconds(run.Sequence.IntervalMs) - timeProvider.GetElapsedTime(run.CompletedAt);
        if (remaining > TimeSpan.Zero)
        {
            double milliseconds = Math.Max(1, Math.Ceiling(remaining.TotalMilliseconds));
            run.Timer!.Change(TimeSpan.FromMilliseconds(milliseconds), Timeout.InfiniteTimeSpan);
            return;
        }

        ExecuteNext(run);
    }

    private sealed class Run(SequenceAction sequence) : IDisposable
    {
        public SequenceAction Sequence { get; } = sequence;

        public int NextIndex { get; set; }

        public long CompletedAt { get; set; }

        public ITimer? Timer { get; set; }

        public void Dispose() => Timer?.Dispose();
    }
}
