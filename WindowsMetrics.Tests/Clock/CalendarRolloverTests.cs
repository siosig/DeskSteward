using WindowsMetrics.Models.Clock;

namespace WindowsMetrics.Tests.Clock;

public class CalendarRolloverTests
{
    [Fact]
    public void DisplayMonth_ShowingCurrentMonth_FollowsIntoNewMonth()
    {
        DateTime month = CalendarRollover.DisplayMonth(
            new DateTime(2026, 12, 1), new DateTime(2026, 12, 31), new DateTime(2027, 1, 1));

        Assert.Equal(new DateTime(2027, 1, 1), month);
    }

    [Fact]
    public void DisplayMonth_ShowingAnotherMonth_StaysThere()
    {
        DateTime month = CalendarRollover.DisplayMonth(
            new DateTime(2026, 3, 1), new DateTime(2026, 12, 31), new DateTime(2027, 1, 1));

        Assert.Equal(new DateTime(2026, 3, 1), month);
    }
}
