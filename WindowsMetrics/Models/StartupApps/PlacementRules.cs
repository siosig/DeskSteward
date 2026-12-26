using WindowsMetrics.Models.Screens;

namespace WindowsMetrics.Models.StartupApps;

using Point = System.Drawing.Point;

public static class PlacementRules
{
    private const int MinVisibleSize = 32;
    private const int MatchTolerance = 2;

    public static (WindowPlacement Target, bool DesktopSkipped) Resolve(
        WindowPlacement saved, int desktopCount, IReadOnlyList<MonitorInfo> monitors)
    {
        bool skipped = saved.Desktop >= 1 && (desktopCount == 0 || desktopCount < saved.Desktop);
        Rectangle bounds = FitToMonitors(saved.Bounds, monitors);
        WindowPlacement target = saved with
        {
            Desktop = skipped ? 0 : saved.Desktop,
            X = bounds.X,
            Y = bounds.Y,
            Width = bounds.Width,
            Height = bounds.Height,
        };
        return (target, skipped);
    }

    public static Rectangle FitToMonitors(Rectangle bounds, IReadOnlyList<MonitorInfo> monitors)
    {
        if (monitors.Count == 0 || monitors.Any(monitor => IsVisibleOn(bounds, monitor.MonitorRect)))
        {
            return bounds;
        }

        Point center = Center(bounds);
        Rectangle work = monitors.MinBy(monitor => SquaredDistance(center, monitor.WorkRect))!.WorkRect;
        int width = Math.Min(bounds.Width, work.Width);
        int height = Math.Min(bounds.Height, work.Height);
        return new Rectangle(
            Math.Clamp(bounds.X, work.Left, work.Right - width),
            Math.Clamp(bounds.Y, work.Top, work.Bottom - height),
            width,
            height);
    }

    public static bool BoundsAndStateMatch(WindowObservation current, WindowPlacement target) =>
        current.State == target.State
        && Math.Abs(current.Bounds.X - target.X) <= MatchTolerance
        && Math.Abs(current.Bounds.Y - target.Y) <= MatchTolerance
        && Math.Abs(current.Bounds.Width - target.Width) <= MatchTolerance
        && Math.Abs(current.Bounds.Height - target.Height) <= MatchTolerance;

    public static bool DesktopMatches(WindowObservation current, WindowPlacement target) =>
        target.Desktop == 0 || current.IsOnAllDesktops || current.Desktop == target.Desktop;

    public static Point WorkspaceOffset(Rectangle bounds, IReadOnlyList<MonitorInfo> monitors)
    {
        Point center = Center(bounds);
        MonitorInfo? nearest = monitors.MinBy(monitor => SquaredDistance(center, monitor.MonitorRect));
        return nearest is null
            ? Point.Empty
            : new Point(
                nearest.WorkRect.Left - nearest.MonitorRect.Left,
                nearest.WorkRect.Top - nearest.MonitorRect.Top);
    }

    public static WindowPlacement ToPlacement(WindowObservation observation) => new()
    {
        Desktop = observation.IsOnAllDesktops ? 0 : observation.Desktop,
        X = observation.Bounds.X,
        Y = observation.Bounds.Y,
        Width = observation.Bounds.Width,
        Height = observation.Bounds.Height,
        State = observation.State,
    };

    private static bool IsVisibleOn(Rectangle bounds, Rectangle monitor)
    {
        var overlap = Rectangle.Intersect(bounds, monitor);
        return overlap.Width >= MinVisibleSize && overlap.Height >= MinVisibleSize;
    }

    private static Point Center(Rectangle bounds) =>
        new(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));

    private static long SquaredDistance(Point point, Rectangle area)
    {
        long dx = Math.Max(Math.Max(area.Left - point.X, point.X - area.Right), 0);
        long dy = Math.Max(Math.Max(area.Top - point.Y, point.Y - area.Bottom), 0);
        return (dx * dx) + (dy * dy);
    }
}
