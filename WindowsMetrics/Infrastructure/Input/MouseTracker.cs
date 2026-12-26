using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Services.Abstractions.Input;

namespace WindowsMetrics.Infrastructure.Input;

using FormsTimer = System.Windows.Forms.Timer;

/// <summary>カーソル位置を一定間隔で調べ、動いたときに知らせる。</summary>
/// <remarks>メッセージループを持つスレッドから使う。タイマーは最初の <see cref="Start"/> で作る。</remarks>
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

        // 変化の検出なので、最初の位置をすぐ知らせないと、動かすまで表示側が (0,0) のままになる。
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
