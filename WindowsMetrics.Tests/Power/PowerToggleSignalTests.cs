using WindowsMetrics.Infrastructure.Power;

namespace WindowsMetrics.Tests.Power;

// Every test uses its own event name so that a running application is never signaled.
public sealed class PowerToggleSignalTests
{
    private readonly string _eventName = "WindowsMetrics_Test_PowerToggle_" + Guid.NewGuid().ToString("N");

    [Fact]
    public void TrySignal_WithoutListener_ReturnsFalse() => Assert.False(PowerToggleSignal.TrySignal(_eventName));

    [Fact]
    public async Task TrySignal_WithListener_InvokesCallbackEachTime()
    {
        using var received = new SemaphoreSlim(0);
        using var listener = new PowerToggleListener(_eventName);
        listener.Start(() => received.Release());

        for (int i = 0; i < 2; i++)
        {
            Assert.True(PowerToggleSignal.TrySignal(_eventName));
            Assert.True(await received.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public void Dispose_Twice_ReleasesEvent()
    {
        var listener = new PowerToggleListener(_eventName);
        listener.Start(() => { });

        listener.Dispose();
        listener.Dispose();

        Assert.False(PowerToggleSignal.TrySignal(_eventName));
    }
}
