using System.Windows;
using WindowsMetrics.Models.Clock;

namespace WindowsMetrics.Tests.Clock;

public class ClockGeometryTests
{
    [Theory]
    [InlineData(0, 0, 0, 0, 0, 0)]
    [InlineData(3, 0, 0, 90, 0, 0)]
    [InlineData(15, 30, 0, 105, 180, 0)]
    [InlineData(12, 0, 45, 0.375, 4.5, 270)]
    public void HandAngles_AreClockwiseDegreesFromTwelve(
        int hour, int minute, int second, double expectedHour, double expectedMinute, double expectedSecond)
    {
        ClockAngles angles = ClockGeometry.HandAngles(new TimeOnly(hour, minute, second));

        Assert.Equal(expectedHour, angles.Hour, precision: 6);
        Assert.Equal(expectedMinute, angles.Minute, precision: 6);
        Assert.Equal(expectedSecond, angles.Second, precision: 6);
    }

    [Theory]
    [InlineData(0, 50, 40)]
    [InlineData(90, 60, 50)]
    [InlineData(180, 50, 60)]
    [InlineData(270, 40, 50)]
    public void PointAt_PlacesAngleOnCircle(double degrees, double expectedX, double expectedY)
    {
        Point point = ClockGeometry.PointAt(new Point(50, 50), 10, degrees);

        Assert.Equal(expectedX, point.X, precision: 6);
        Assert.Equal(expectedY, point.Y, precision: 6);
    }
}
