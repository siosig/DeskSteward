using System.Windows;

namespace WindowsMetrics.Models.Clock;

/// <summary>Hand directions in degrees, clockwise from 12 o'clock.</summary>
public readonly record struct ClockAngles(double Hour, double Minute, double Second);

/// <summary>Pure analog-clock geometry, unit-testable without a UI thread.</summary>
public static class ClockGeometry
{
    public static ClockAngles HandAngles(TimeOnly time) => new(
        time.Hour % 12 * 30 + time.Minute * 0.5 + time.Second / 120.0,
        time.Minute * 6 + time.Second * 0.1,
        time.Second * 6);

    public static Point PointAt(Point center, double radius, double degrees)
    {
        double radians = degrees * Math.PI / 180;
        return new Point(center.X + radius * Math.Sin(radians), center.Y - radius * Math.Cos(radians));
    }
}
