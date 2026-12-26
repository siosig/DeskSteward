namespace WindowsMetrics.Tests.Support.Features;

/// <summary><see cref="TimeProvider"/> that advances only by <see cref="Advance"/> and calls expired timers synchronously.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly List<ManualTimer> _timers = [];
    private TimeSpan _elapsed;

    /// <summary>Number of timers that have not been disposed.</summary>
    public int ActiveTimerCount => _timers.Count;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override long GetTimestamp() => _elapsed.Ticks;

    public override DateTimeOffset GetUtcNow() => _start + _elapsed;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        _timers.Add(timer);
        return timer;
    }

    public void Advance(TimeSpan delta)
    {
        _elapsed += delta;
        foreach (ManualTimer timer in _timers.ToArray())
        {
            timer.FireIfDue();
        }
    }

    /// <summary>Calls the pending timers without advancing time. Reproduces a premature expiry.</summary>
    public void FireTimersEarly()
    {
        foreach (ManualTimer timer in _timers.ToArray())
        {
            timer.Fire();
        }
    }

    // Periodic timers are not used, so firing is limited to once.
    private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
    {
        private TimeSpan? _dueAt;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            _dueAt = dueTime == Timeout.InfiniteTimeSpan ? null : owner._elapsed + dueTime;
            return true;
        }

        public void FireIfDue()
        {
            if (_dueAt <= owner._elapsed)
            {
                Fire();
            }
        }

        public void Fire()
        {
            if (_dueAt is not null)
            {
                _dueAt = null;
                callback(state);
            }
        }

        public void Dispose()
        {
            _dueAt = null;
            owner._timers.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
