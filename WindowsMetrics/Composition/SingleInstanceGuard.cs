namespace WindowsMetrics.Composition;

/// <summary>名前付きミューテックスで、アプリが 1 つだけ動くようにする。</summary>
internal sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    private bool _disposed;

    private SingleInstanceGuard(Mutex mutex) => _mutex = mutex;

    public static SingleInstanceGuard? TryAcquire(string name)
    {
        var mutex = new Mutex(initiallyOwned: true, name, out var createdNew);
        if (createdNew) return new SingleInstanceGuard(mutex);

        mutex.Dispose();
        return null;
    }

    // ミューテックスは取得したスレッドしか解放できないので、同じスレッドで呼ぶ。
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
