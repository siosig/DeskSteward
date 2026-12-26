using Microsoft.Extensions.Logging;
using DeskSteward.Models.Display;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.Services;

/// <summary>Applies fetched results to the UI thread one at a time.</summary>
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
                // Queuing the next one before the apply finishes would let the dispatcher queue keep growing when the UI is slow.
                await dispatcher.InvokeAsync(() => apply(snapshot)).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Termination due to disposal is not an error.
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
