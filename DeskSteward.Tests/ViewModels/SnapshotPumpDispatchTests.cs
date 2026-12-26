using Microsoft.Extensions.Logging.Abstractions;
using DeskSteward.Infrastructure.Threading;
using DeskSteward.Models.Display;
using DeskSteward.Services;
using DeskSteward.Tests.Support;

namespace DeskSteward.Tests.ViewModels;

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
