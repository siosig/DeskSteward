namespace DeskSteward.Models.Hotkeys;

using Rectangle = System.Drawing.Rectangle;

/// <summary>Computes the rectangle for screen edge placement.</summary>
public static class ScreenEdgeLayout
{
    private const int FirstCommandId = 29;
    private const int LastCommandId = 36;

    /// <summary>Returns the position for a command ID. Null for IDs that are not screen edge placements.</summary>
    public static ScreenEdge? FromCommandId(int id) =>
        id is >= FirstCommandId and <= LastCommandId ? (ScreenEdge)(id - FirstCommandId) : null;

    /// <summary>Returns the destination rectangle within the work area.</summary>
    public static Rectangle Place(Rectangle workArea, ScreenEdge edge)
    {
        // Even when a dimension is odd, the right and bottom sides use the rounded-down half.
        int halfWidth = workArea.Width / 2;
        int halfHeight = workArea.Height / 2;
        int left = workArea.Left;
        int top = workArea.Top;

        return edge switch
        {
            ScreenEdge.BottomLeft => new(left, top + halfHeight, halfWidth, halfHeight),
            ScreenEdge.Bottom => new(left, top + halfHeight, workArea.Width, halfHeight),
            ScreenEdge.BottomRight => new(left + halfWidth, top + halfHeight, halfWidth, halfHeight),
            ScreenEdge.Left => new(left, top, halfWidth, workArea.Height),
            ScreenEdge.Right => new(left + halfWidth, top, halfWidth, workArea.Height),
            ScreenEdge.TopLeft => new(left, top, halfWidth, halfHeight),
            ScreenEdge.Top => new(left, top, workArea.Width, halfHeight),
            ScreenEdge.TopRight => new(left + halfWidth, top, halfWidth, halfHeight),
            _ => throw new ArgumentOutOfRangeException(nameof(edge), edge, null),
        };
    }
}
