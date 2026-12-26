using System.Windows;
using System.Windows.Media;
using WindowsMetrics.Models.Clock;

namespace WindowsMetrics.Views.Controls;

/// <summary>Faint analog clock drawn as a backdrop; takes no layout space of its own.</summary>
public class AnalogClock : FrameworkElement
{
    private static readonly Pen RimPen = CreatePen(0x40, Colors.White, 3);
    private static readonly Pen TickPen = CreatePen(0x60, Colors.White, 3);
    private static readonly Pen HourPen = CreatePen(0xC0, Color.FromRgb(0x2F, 0x6B, 0xFF), 6);
    private static readonly Pen MinutePen = CreatePen(0xC0, Color.FromRgb(0xFF, 0x45, 0x45), 4);
    private static readonly Pen SecondPen = CreatePen(0x90, Colors.White, 2);

    private TimeOnly _time;

    public void SetTime(TimeOnly time)
    {
        _time = time;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        double radius = Math.Min(ActualWidth, ActualHeight) / 2 - RimPen.Thickness / 2;
        if (radius <= 0)
            return;

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        drawingContext.DrawEllipse(null, RimPen, center, radius, radius);
        for (int hour = 0; hour < 12; hour++)
        {
            drawingContext.DrawLine(TickPen,
                ClockGeometry.PointAt(center, radius * 0.85, hour * 30),
                ClockGeometry.PointAt(center, radius, hour * 30));
        }

        ClockAngles angles = ClockGeometry.HandAngles(_time);
        DrawHand(drawingContext, HourPen, center, radius * 0.5, angles.Hour);
        DrawHand(drawingContext, MinutePen, center, radius * 0.75, angles.Minute);
        DrawHand(drawingContext, SecondPen, center, radius * 0.85, angles.Second);
    }

    private static void DrawHand(DrawingContext drawingContext, Pen pen, Point center, double length, double degrees) =>
        drawingContext.DrawLine(pen, center, ClockGeometry.PointAt(center, length, degrees));

    private static Pen CreatePen(byte alpha, Color color, double thickness)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        pen.Freeze();
        return pen;
    }
}
