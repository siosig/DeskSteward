namespace DeskSteward.Models.Hotkeys;

// The order follows command IDs 29-36 (ScreenEdgeLayout.FromCommandId depends on it).
/// <summary>Screen edge position to snap a window to.</summary>
public enum ScreenEdge
{
    BottomLeft,
    Bottom,
    BottomRight,
    Left,
    Right,
    TopLeft,
    Top,
    TopRight,
}
