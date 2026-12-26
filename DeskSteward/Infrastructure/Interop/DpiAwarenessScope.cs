namespace DeskSteward.Infrastructure.Interop;

/// <summary>Makes the calling thread Per-Monitor V2 until Dispose.</summary>
internal readonly ref struct DpiAwarenessScope
{
    private readonly nint _previous;

    private DpiAwarenessScope(nint previous) => _previous = previous;

    public static DpiAwarenessScope EnterPerMonitorV2() =>
        new(NativeMethods.SetThreadDpiAwarenessContext(NativeConstants.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2));

    public void Dispose()
    {
        // 0 means the switch failed, so there is nothing to restore.
        if (_previous != 0)
        {
            NativeMethods.SetThreadDpiAwarenessContext(_previous);
        }
    }
}
