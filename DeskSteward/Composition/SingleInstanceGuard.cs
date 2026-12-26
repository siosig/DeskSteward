namespace DeskSteward.Composition;

/// <summary>Uses named mutexes so that only one instance of the app runs.</summary>
internal sealed class SingleInstanceGuard : IDisposable
{
    private readonly Stack<Mutex> _mutexes;

    private SingleInstanceGuard(Stack<Mutex> mutexes) => _mutexes = mutexes;

    public static SingleInstanceGuard? TryAcquire(params ReadOnlySpan<string> names)
    {
        var acquired = new Stack<Mutex>(names.Length);
        foreach (var name in names)
        {
            var mutex = new Mutex(initiallyOwned: true, name, out var createdNew);
            if (createdNew)
            {
                acquired.Push(mutex);
                continue;
            }

            mutex.Dispose();
            Release(acquired);
            return null;
        }

        return new SingleInstanceGuard(acquired);
    }

    // Only the thread that acquired a mutex can release it, so call this on the same thread.
    public void Dispose() => Release(_mutexes);

    // Popping releases in reverse order of acquisition and leaves nothing for a second call.
    private static void Release(Stack<Mutex> mutexes)
    {
        while (mutexes.TryPop(out var mutex))
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }
}
