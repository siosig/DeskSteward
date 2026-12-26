using System.Windows.Threading;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Infrastructure.Threading;

/// <summary>Runs the integrated features on a dedicated STA dispatcher thread started on first use.</summary>
public sealed class FeatureThread : IFeatureDispatcher, IDisposable
{
    private const string ThreadName = "WindowsMetrics.Features";

    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(2);

    private readonly Lock _gate = new();
    private Thread? _thread;
    private Dispatcher? _dispatcher;
    private bool _disposed;

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        GetDispatcher()?.BeginInvoke(DispatcherPriority.Normal, action);
    }

    public Task InvokeAsync(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var dispatcher = GetDispatcher();
        return dispatcher is null
            ? Task.FromCanceled(new CancellationToken(canceled: true))
            : dispatcher.InvokeAsync(action).Task;
    }

    public Task<T> InvokeAsync<T>(Func<T> func)
    {
        ArgumentNullException.ThrowIfNull(func);
        var dispatcher = GetDispatcher();
        return dispatcher is null
            ? Task.FromCanceled<T>(new CancellationToken(canceled: true))
            : dispatcher.InvokeAsync(func).Task;
    }

    public void Dispose()
    {
        Thread? thread;
        Dispatcher? dispatcher;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            thread = _thread;
            dispatcher = _dispatcher;
        }

        // InvokeShutdown は機能スレッドが応答しないと戻らず、待ちの上限を守れないので非同期版を使う。
        dispatcher?.BeginInvokeShutdown(DispatcherPriority.Send);
        if (thread != Thread.CurrentThread)
        {
            thread?.Join(ShutdownTimeout);
        }
    }

    private Dispatcher? GetDispatcher()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            return _dispatcher ??= Start();
        }
    }

    private Dispatcher Start()
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        _thread = new Thread(() => Run(ready)) { Name = ThreadName, IsBackground = true };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }

    private static void Run(TaskCompletionSource<Dispatcher> ready)
    {
        NativeMethods.SetThreadDpiAwarenessContext(NativeConstants.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        var dispatcher = Dispatcher.CurrentDispatcher;
        dispatcher.UnhandledException += OnUnhandledException;
        ready.SetResult(dispatcher);
        Dispatcher.Run();
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        FeatureLog.App.Error(e.Exception, "Unhandled exception on the feature thread");
    }
}
