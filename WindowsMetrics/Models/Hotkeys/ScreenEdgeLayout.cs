namespace WindowsMetrics.Models.Hotkeys;

using Rectangle = System.Drawing.Rectangle;

/// <summary>画面端への配置の矩形を求める。</summary>
public static class ScreenEdgeLayout
{
    private const int FirstCommandId = 29;
    private const int LastCommandId = 36;

    /// <summary>コマンド ID に対応する位置を返す。画面端の配置でない ID は null。</summary>
    public static ScreenEdge? FromCommandId(int id) =>
        id is >= FirstCommandId and <= LastCommandId ? (ScreenEdge)(id - FirstCommandId) : null;

    /// <summary>作業領域の中の配置先の矩形を返す。</summary>
    public static Rectangle Place(Rectangle workArea, ScreenEdge edge)
    {
        // 寸法が奇数でも、右側と下側は切り捨てた半分を使う。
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
