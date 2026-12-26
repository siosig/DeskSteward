namespace WindowsMetrics.Services.Abstractions.Input;

public interface IMouseTracker : IDisposable
{
    event Action<int, int>? PositionChanged;

    bool IsRunning { get; }

    void Start(int intervalMs = 16);

    void StopTracking();
}
