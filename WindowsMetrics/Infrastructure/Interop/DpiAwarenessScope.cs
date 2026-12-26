namespace WindowsMetrics.Infrastructure.Interop;

/// <summary>呼び出したスレッドを Dispose まで Per-Monitor V2 にする。</summary>
internal readonly ref struct DpiAwarenessScope
{
    private readonly nint _previous;

    private DpiAwarenessScope(nint previous) => _previous = previous;

    public static DpiAwarenessScope EnterPerMonitorV2() =>
        new(NativeMethods.SetThreadDpiAwarenessContext(NativeConstants.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2));

    public void Dispose()
    {
        // 0 は切り替えに失敗したことを表すので、戻す対象が無い。
        if (_previous != 0)
        {
            NativeMethods.SetThreadDpiAwarenessContext(_previous);
        }
    }
}
