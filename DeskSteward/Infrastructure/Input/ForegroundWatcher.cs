using System.Windows.Threading;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Services.Abstractions.Windows;
using DeskSteward.Services.Diagnostics;

namespace DeskSteward.Infrastructure.Input;

/// <summary>Reports foreground window changes. The hook is installed only while there are subscribers.</summary>
/// <remarks>Subscribe and unsubscribe on the feature thread. Notifications are also posted to the Dispatcher of the same thread.</remarks>
public sealed class ForegroundWatcher : IForegroundWatcher
{
    // Held in a field so that the delegate is not collected while registered.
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
