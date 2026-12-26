using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Hotkeys;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Hotkeys;

using ICommandExecutor = WindowsMetrics.Services.Abstractions.Hotkeys.ICommandExecutor;

/// <summary>内部コマンドを間隔を置いて順に実行する。公開メンバは機能スレッドから呼ぶ。</summary>
public sealed class CommandSequenceRunner(
    ICommandExecutor executor,
    TimeProvider timeProvider,
    Action<Action> post)
{
    // Only the feature thread touches this, so no lock is used.
    private readonly List<Run> _runs = [];

    /// <summary>1 つ目をすぐに実行し、残りを予約する。同じ内容が実行中なら何もせず false。</summary>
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

    /// <summary>実行中の連続コマンドの残りをすべて中止する。</summary>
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
