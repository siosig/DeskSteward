using WindowsMetrics.Models.Screens;

namespace WindowsMetrics.Models.Overlays;

using Point = System.Drawing.Point;

public static class BackgroundImagePlacement
{
    // Reference DPI for logical px (100%). Same value as BackgroundImageLayout.BaseDpi.
    private const int BaseDpi = 96;

    public sealed record PlacementResult(Rectangle Rect, MonitorInfo Monitor, bool UsedPrimaryFallback);

    public sealed record CommitResult(Rectangle Rect, MonitorInfo Monitor, BackgroundImagePosition Position);

    public static PlacementResult? Resolve(
        IReadOnlyList<MonitorInfo> monitors,
        BackgroundImagePosition? position,
        int logicalSize,
        int defaultLogicalMargin)
    {
        if (monitors.Count == 0)
        {
            return null;
        }

        MonitorInfo primary = Primary(monitors);

        if (position is null)
        {
            Rectangle defaultRect = BackgroundImageLayout.Compute(primary.WorkRect, primary.DpiX, logicalSize, defaultLogicalMargin);
            return new PlacementResult(defaultRect, primary, UsedPrimaryFallback: false);
        }

        MonitorInfo? matched = null;
        foreach (MonitorInfo monitor in monitors)
        {
            if (KeyMatches(monitor, position.MonitorId))
            {
                matched = monitor;
                break;
            }
        }

        MonitorInfo target = matched ?? primary;
        Rectangle work = target.WorkRect;
        int size = SizeFor(target, logicalSize);
        int ox = ToPhysical(position.OffsetX, target);
        int oy = ToPhysical(position.OffsetY, target);

        int x = position.Anchor is BackgroundImageAnchor.TopLeft or BackgroundImageAnchor.BottomLeft
            ? work.Left + ox
            : work.Right - ox - size;
        int y = position.Anchor is BackgroundImageAnchor.TopLeft or BackgroundImageAnchor.TopRight
            ? work.Top + oy
            : work.Bottom - oy - size;

        x = Math.Clamp(x, work.Left, work.Right - size);
        y = Math.Clamp(y, work.Top, work.Bottom - size);

        return new PlacementResult(new Rectangle(x, y, size, size), target, UsedPrimaryFallback: matched is null);
    }

    public static CommitResult? Commit(IReadOnlyList<MonitorInfo> monitors, Rectangle dropRect)
    {
        MonitorInfo? target = SelectMonitor(monitors, dropRect);
        if (target is null)
        {
            return null;
        }

        Rectangle work = target.WorkRect;
        int size = Math.Max(1, Math.Min(dropRect.Width, Math.Min(work.Width, work.Height)));

        int x = Math.Clamp(dropRect.X, work.Left, work.Right - size);
        int y = Math.Clamp(dropRect.Y, work.Top, work.Bottom - size);

        // When exactly at the center, it becomes right and top (isLeft is <, isTop is <=).
        bool isLeft = x + size / 2.0 < work.Left + work.Width / 2.0;
        bool isTop = y + size / 2.0 <= work.Top + work.Height / 2.0;
        BackgroundImageAnchor anchor = isTop
            ? (isLeft ? BackgroundImageAnchor.TopLeft : BackgroundImageAnchor.TopRight)
            : (isLeft ? BackgroundImageAnchor.BottomLeft : BackgroundImageAnchor.BottomRight);

        int offXpx = isLeft ? x - work.Left : work.Right - (x + size);
        int offYpx = isTop ? y - work.Top : work.Bottom - (y + size);

        var position = new BackgroundImagePosition(
            target.IdentityKey,
            anchor,
            ToLogical(offXpx, target),
            ToLogical(offYpx, target));

        return new CommitResult(new Rectangle(x, y, size, size), target, position);
    }

    public static MonitorInfo? SelectMonitor(IReadOnlyList<MonitorInfo> monitors, Rectangle rect)
    {
        if (monitors.Count == 0)
        {
            return null;
        }

        MonitorInfo? bestOverlap = null;
        long bestOverlapArea = 0L;

        // Loop by index to avoid allocating an enumerator (called on every mouse move during a drag).
        for (int i = 0; i < monitors.Count; i++)
        {
            MonitorInfo monitor = monitors[i];
            var intersection = Rectangle.Intersect(monitor.MonitorRect, rect);
            long area = (long)intersection.Width * intersection.Height;
            if (area <= 0)
            {
                continue;
            }

            if (bestOverlap is null || area > bestOverlapArea || (area == bestOverlapArea && IsPreferredOver(monitor, bestOverlap)))
            {
                bestOverlap = monitor;
                bestOverlapArea = area;
            }
        }

        if (bestOverlap is not null)
        {
            return bestOverlap;
        }

        double centerX = rect.Left + rect.Width / 2.0;
        double centerY = rect.Top + rect.Height / 2.0;

        MonitorInfo? nearest = null;
        double nearestDistanceSquared = double.MaxValue;

        for (int i = 0; i < monitors.Count; i++)
        {
            MonitorInfo monitor = monitors[i];
            double distanceSquared = DistanceSquaredToRect(centerX, centerY, monitor.MonitorRect);
            if (nearest is null || distanceSquared < nearestDistanceSquared || (distanceSquared == nearestDistanceSquared && IsPreferredOver(monitor, nearest)))
            {
                nearest = monitor;
                nearestDistanceSquared = distanceSquared;
            }
        }

        return nearest;
    }

    public static int SizeFor(MonitorInfo monitor, int logicalSize)
    {
        int scaled = ScaledSize(logicalSize, EffectiveDpi(monitor));
        int maxFit = Math.Min(monitor.WorkRect.Width, monitor.WorkRect.Height);
        return Math.Max(1, Math.Min(scaled, maxFit));
    }

    public static bool ExceedsDragThreshold(Point start, Point current, int cxDrag, int cyDrag)
        => Math.Abs(current.X - start.X) > cxDrag || Math.Abs(current.Y - start.Y) > cyDrag;

    public static Rectangle FollowPointer(Rectangle startRect, Point startCursor, Point cursor)
    {
        int dx = cursor.X - startCursor.X;
        int dy = cursor.Y - startCursor.Y;
        return new Rectangle(startRect.X + dx, startRect.Y + dy, startRect.Width, startRect.Height);
    }

    public static Rectangle RescaleAroundGrabPoint(Rectangle rect, Point cursor, int newSize)
    {
        // Avoid division by zero when rect.Width / rect.Height is 0; rx/ry are treated as 0.
        double rx = rect.Width == 0 ? 0.0 : Math.Clamp((cursor.X - rect.X) / (double)rect.Width, 0.0, 1.0);
        double ry = rect.Height == 0 ? 0.0 : Math.Clamp((cursor.Y - rect.Y) / (double)rect.Height, 0.0, 1.0);

        int x = cursor.X - (int)Math.Round(rx * newSize, MidpointRounding.AwayFromZero);
        int y = cursor.Y - (int)Math.Round(ry * newSize, MidpointRounding.AwayFromZero);

        return new Rectangle(x, y, newSize, newSize);
    }

    // ==== Common definitions ====

    private static int EffectiveDpi(MonitorInfo monitor) => monitor.DpiX == 0 ? BaseDpi : (int)monitor.DpiX;

    // Same rounding as BackgroundImageLayout.Compute (shared; MulDiv is made internal and called directly).
    private static int ScaledSize(int logicalValue, int dpi) => BackgroundImageLayout.MulDiv(logicalValue, dpi, BaseDpi);

    private static int ToPhysical(double offset, MonitorInfo monitor)
        => (int)Math.Round(offset * EffectiveDpi(monitor) / BaseDpi, MidpointRounding.AwayFromZero);

    private static double ToLogical(double px, MonitorInfo monitor)
        => Math.Round(px * BaseDpi / EffectiveDpi(monitor), 2, MidpointRounding.AwayFromZero);

    // The first element with IsPrimary true. Otherwise monitors[0].
    // The caller must have already verified that monitors is not empty.
    private static MonitorInfo Primary(IReadOnlyList<MonitorInfo> monitors)
    {
        foreach (MonitorInfo monitor in monitors)
        {
            if (monitor.IsPrimary)
            {
                return monitor;
            }
        }
        return monitors[0];
    }

    private static bool KeyMatches(MonitorInfo monitor, string id)
        => !string.IsNullOrEmpty(id) && string.Equals(monitor.IdentityKey, id, StringComparison.OrdinalIgnoreCase);

    // Tie-break of SelectMonitor: the primary takes priority. Earlier enumeration order is guaranteed by the caller
    // (not replacing on a tie when false = keeping the first one).
    private static bool IsPreferredOver(MonitorInfo candidate, MonitorInfo currentBest)
        => candidate.IsPrimary && !currentBest.IsPrimary;

    // Squared shortest distance from the center of rect to monitorRect (0 if inside the rectangle).
    // Computed as the distance to the nearest point obtained by Clamp(center, min, max) for each of X and Y.
    private static double DistanceSquaredToRect(double centerX, double centerY, Rectangle monitorRect)
    {
        double closestX = Math.Clamp(centerX, monitorRect.Left, monitorRect.Right);
        double closestY = Math.Clamp(centerY, monitorRect.Top, monitorRect.Bottom);
        double dx = centerX - closestX;
        double dy = centerY - closestY;
        return dx * dx + dy * dy;
    }
}
