using WindowsMetrics.Models.Screens;

namespace WindowsMetrics.Models.Overlays;

using Point = System.Drawing.Point;

public enum DragPhase { None, Pressed, Dragging }

public readonly record struct DragMove(Rectangle Rect, MonitorInfo? Monitor);

public sealed class DragSession
{
    private Point _startCursor;
    private Rectangle _startRect;
    private IReadOnlyList<MonitorInfo> _monitors = [];

    public DragPhase Phase { get; private set; }

    public bool IsActive => Phase != DragPhase.None;

    public void Begin(Point cursor, Rectangle rect, IReadOnlyList<MonitorInfo> monitors)
    {
        Phase = DragPhase.Pressed;
        Rebase(cursor, rect);
        _monitors = monitors;
    }

    public void UpdateMonitors(IReadOnlyList<MonitorInfo> monitors) => _monitors = monitors;

    public DragMove? Move(Point cursor, int cxDrag, int cyDrag)
    {
        if (Phase == DragPhase.None
            || (Phase == DragPhase.Pressed
                && !BackgroundImagePlacement.ExceedsDragThreshold(_startCursor, cursor, cxDrag, cyDrag)))
        {
            return null;
        }
        Phase = DragPhase.Dragging;
        Rectangle rect = BackgroundImagePlacement.FollowPointer(_startRect, _startCursor, cursor);
        return new DragMove(rect, BackgroundImagePlacement.SelectMonitor(_monitors, rect));
    }

    public void Rebase(Point cursor, Rectangle rect)
    {
        _startCursor = cursor;
        _startRect = rect;
    }

    public bool End()
    {
        bool wasDragging = Phase == DragPhase.Dragging;
        Phase = DragPhase.None;
        return wasDragging;
    }
}
