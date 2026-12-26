namespace WindowsMetrics.Models.Hotkeys;

// 並びはコマンド ID 29〜36 の順（ScreenEdgeLayout.FromCommandId が依存する）。
/// <summary>ウィンドウを寄せる画面端の位置。</summary>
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
