using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.Infrastructure.Features;

/// <summary>
/// Holds the single-instance mutex of the Kuroko app while the integrated features run,
/// so that the two never hook and apply rules at the same time.
/// </summary>
public sealed class KurokoGuard(string mutexName = "Kuroko_SingleInstance") : IKurokoGuard, IDisposable
{
    private Mutex? _mutex;

    public bool TryHold()
    {
        if (_mutex is not null)
        {
            return true;
        }

        var mutex = new Mutex(false, mutexName, out bool createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return false;
        }

        _mutex = mutex;
        return true;
    }

    public void Release()
    {
        _mutex?.Dispose();
        _mutex = null;
    }

    public void Dispose() => Release();
}
