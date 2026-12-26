using Microsoft.Extensions.Logging.Abstractions;
using WindowsMetrics.Infrastructure.Threading;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Services;
using WindowsMetrics.Tests.Support;

namespace WindowsMetrics.Tests.ViewModels;

[Collection(WpfCollection.Name)]
public sealed class SnapshotPumpDispatchTests(WpfFixture wpf)
{
    [Fact]
    public async Task Start_WrittenFromAnotherThread_AppliesOnUiThread()
    {
        var channel = new MetricsChannel();
        var onUiThread = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var pump = new SnapshotPump(
            channel, new WpfUiDispatcher(wpf.Dispatcher), NullLogger<SnapshotPump>.Instance);

        pump.Start(_ => onUiThread.SetResult(wpf.Dispatcher.CheckAccess()));
        Assert.True(channel.Writer.TryWrite(new MetricsSnapshot()));

        Assert.True(await onUiThread.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }
}
