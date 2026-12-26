using DeskSteward.Infrastructure.Interop;
using DeskSteward.Services.Abstractions.Input;

namespace DeskSteward.Infrastructure.Input;

using FormsTimer = System.Windows.Forms.Timer;

/// <summary>Checks the cursor position at regular intervals and reports when it moves.</summary>
/// <remarks>Use from a thread with a message loop. The timer is created on the first <see cref="Start"/>.</remarks>
public sealed class MouseTracker : IMouseTracker
{
    private FormsTimer? _timer;
    private POINT _lastPosition;
    private bool _disposed;

    public event Action<int, int>? PositionChanged;

    public bool IsRunning => _timer?.Enabled ?? false;

    public void Start(int intervalMs = 16)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning)
        {
            return;
        }

        if (_timer is null)
        {
            _timer = new FormsTimer();
            _timer.Tick += OnTick;
        }

        _timer.Interval = Math.Max(1, intervalMs);
        _timer.Start();

        // This detects changes, so unless the initial position is reported immediately, the display stays at (0,0) until the cursor moves.
        NativeMethods.GetCursorPos(out _lastPosition);
        PositionChanged?.Invoke(_lastPosition.X, _lastPosition.Y);
    }

    public void StopTracking() => _timer?.Stop();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer?.Dispose();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!NativeMethods.GetCursorPos(out POINT current))
        {
            return;
        }

        if (current.X != _lastPosition.X || current.Y != _lastPosition.Y)
        {
            _lastPosition = current;
            PositionChanged?.Invoke(current.X, current.Y);
        }
    }
}
