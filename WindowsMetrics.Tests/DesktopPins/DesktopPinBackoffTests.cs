using WindowsMetrics.Models.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins;

public sealed class DesktopPinBackoffTests
{
    private static List<int> Drain(DesktopPinBackoff backoff)
    {
        List<int> delays = [];
        while (delays.Count < 100 && backoff.TryNext(out int delay))
        {
            delays.Add(delay);
        }
        return delays;
    }

    [Fact]
    public void Delays_DoubleUpToTenMinutesAndStop()
    {
        Assert.Equal(
            [100, 200, 400, 800, 1600, 3200, 6400, 12800, 25600, 51200, 102400, 204800, 409600, 600000],
            Drain(new DesktopPinBackoff(100, 600_000)));
    }

    [Fact]
    public void Reset_StartsOverFromInitialDelay()
    {
        DesktopPinBackoff backoff = new(100, 400);
        Drain(backoff);

        backoff.Reset();

        Assert.Equal([100, 200, 400], Drain(backoff));
    }
}
