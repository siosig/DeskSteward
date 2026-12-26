using WindowsMetrics.Services.Abstractions.Power;

namespace WindowsMetrics.Infrastructure.Power;

/// <summary>Waits for the <c>/powertoggle</c> signal on a dedicated thread. The callback runs on that thread.</summary>
public sealed class PowerToggleListener(string eventName = PowerToggleSignal.EventName) : IPowerToggleListener
{
    private EventWaitHandle? _signal;
    private ManualResetEvent? _stop;
    private Thread? _waitThread;
    private bool _disposed;

    /// <summary>Starts waiting. Calls after the first one are ignored.</summary>
    public void Start(Action onSignaled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_waitThread is not null)
        {
            return;
        }

        var signal = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, eventName);
        var stop = new ManualResetEvent(initialState: false);
        _signal = signal;
        _stop = stop;
        _waitThread = new Thread(() => WaitLoop(signal, stop, onSignaled))
        {
            IsBackground = true,
            Name = "WindowsMetrics.PowerToggle",
        };
        _waitThread.Start();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stop?.Set();
        _waitThread?.Join();
        _signal?.Dispose();
        _stop?.Dispose();
    }

    private static void WaitLoop(EventWaitHandle signal, ManualResetEvent stop, Action onSignaled)
    {
        WaitHandle[] handles = [signal, stop];
        while (WaitHandle.WaitAny(handles) == 0)
        {
            onSignaled();
        }
    }
}
