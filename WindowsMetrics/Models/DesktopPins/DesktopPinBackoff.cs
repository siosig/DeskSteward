namespace WindowsMetrics.Models.DesktopPins;

public sealed class DesktopPinBackoff(int initialDelayMs, int maxDelayMs)
{
    private readonly int _initialDelayMs = initialDelayMs;
    private readonly int _maxDelayMs = maxDelayMs;
    private int _nextDelayMs = initialDelayMs;
    private bool _exhausted;

    public bool TryNext(out int delayMs)
    {
        if (_exhausted)
        {
            delayMs = 0;
            return false;
        }

        delayMs = Math.Min(_nextDelayMs, _maxDelayMs);
        _exhausted = delayMs == _maxDelayMs;
        _nextDelayMs = delayMs * 2;
        return true;
    }

    public void Reset()
    {
        _nextDelayMs = _initialDelayMs;
        _exhausted = false;
    }
}
