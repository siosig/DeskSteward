using System.Windows.Threading;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Services.Abstractions.Windows;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Infrastructure.Input;

/// <summary>前面ウィンドウの切り替えを知らせる。購読がある間だけフックを入れる。</summary>
/// <remarks>購読と解除は機能スレッドで行う。通知も同じスレッドの Dispatcher に積んで届ける。</remarks>
public sealed class ForegroundWatcher : IForegroundWatcher
{
    // 登録中にデリゲートが回収されないように、フィールドで持つ。
    private readonly WinEventProc _winEventProc;
    private readonly Action _notify;

    private Action? _subscribers;
    private Dispatcher? _dispatcher;
    private nint _hook;

    public ForegroundWatcher()
    {
        _winEventProc = HandleWinEvent;
        _notify = () => _subscribers?.Invoke();
    }

    public bool IsRunning => _hook != 0;

    public IDisposable Subscribe(Action onForegroundChanged)
    {
        ArgumentNullException.ThrowIfNull(onForegroundChanged);

        _subscribers += onForegroundChanged;
        if (_hook == 0)
        {
            Install();
        }

        return new Subscription(this, onForegroundChanged);
    }

    private void Install()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _hook = NativeMethods.SetWinEventHook(
            NativeConstants.EVENT_SYSTEM_FOREGROUND,
            NativeConstants.EVENT_SYSTEM_FOREGROUND,
            0,
            _winEventProc,
            0,
            0,
            NativeConstants.WINEVENT_OUTOFCONTEXT);

        if (_hook == 0)
        {
            FeatureLog.Hook.Warning("Foreground event hook could not be installed");
        }
        else
        {
            FeatureLog.Hook.Information("Foreground event hook started");
        }
    }

    private void Unsubscribe(Action onForegroundChanged)
    {
        _subscribers -= onForegroundChanged;
        if (_subscribers is null && _hook != 0)
        {
            NativeMethods.UnhookWinEvent(_hook);
            _hook = 0;
            FeatureLog.Hook.Information("Foreground event hook stopped");
        }
    }

    private void HandleWinEvent(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint idEventThread,
        uint dwmsEventTime) => _dispatcher?.BeginInvoke(_notify);

    private sealed class Subscription(ForegroundWatcher owner, Action callback) : IDisposable
    {
        private ForegroundWatcher? _owner = owner;

        public void Dispose()
        {
            _owner?.Unsubscribe(callback);
            _owner = null;
        }
    }
}
