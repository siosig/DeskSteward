using Microsoft.Extensions.Logging;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Services;

/// <summary>取得結果を 1 件ずつ UI スレッドに適用する。</summary>
public sealed partial class SnapshotPump(
    MetricsChannel channel, IUiDispatcher dispatcher, ILogger<SnapshotPump> logger) : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private bool _started;
    private bool _disposed;

    internal Task Completion { get; private set; } = Task.CompletedTask;

    public void Start(Action<MetricsSnapshot> apply)
    {
        if (_started) throw new InvalidOperationException("The pump is already started.");
        _started = true;
        Completion = ConsumeAsync(apply, _cts.Token);
    }

    private async Task ConsumeAsync(Action<MetricsSnapshot> apply, CancellationToken ct)
    {
        try
        {
            await foreach (var snapshot in channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                // 適用が終わる前に次を積むと、UI が遅いときにディスパッチャーの列が伸び続ける。
                await dispatcher.InvokeAsync(() => apply(snapshot)).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // 破棄による終了は異常ではない。
        }
        catch (Exception ex)
        {
            LogConsumeFailed(logger, ex);
        }
    }

    [LoggerMessage(LogLevel.Error, "Applying metrics to the window failed; updates stopped")]
    private static partial void LogConsumeFailed(ILogger logger, Exception exception);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
    }
}
