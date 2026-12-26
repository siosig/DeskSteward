using System.Drawing;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Screens;

namespace WindowsMetrics.Tests.Overlays;

public sealed class DragSessionTests
{
    private const int Threshold = 4;
    private static readonly Point Start = new(100, 100);
    private static readonly Rectangle StartRect = new(80, 80, 64, 64);

    private static DragSession Begun(params MonitorInfo[] monitors)
    {
        var session = new DragSession();
        session.Begin(Start, StartRect, monitors);
        return session;
    }

    private static MonitorInfo Monitor(int left, uint dpi) =>
        new(new Rectangle(left, 0, 1920, 1080), new Rectangle(left, 0, 1920, 1040), IsPrimary: true, DpiX: dpi, DpiY: dpi);

    [Fact]
    public void NewSession_IsInactive_AndIgnoresMoveAndEnd()
    {
        var session = new DragSession();

        Assert.Equal(DragPhase.None, session.Phase);
        Assert.False(session.IsActive);
        Assert.Null(session.Move(new Point(500, 500), Threshold, Threshold));
        Assert.False(session.End());
    }

    [Fact]
    public void Move_BelowThreshold_ReturnsNullAndStaysPressed()
    {
        DragSession session = Begun();

        Assert.Null(session.Move(new Point(101, 101), Threshold, Threshold));
        Assert.Equal(DragPhase.Pressed, session.Phase);
        Assert.True(session.IsActive);
    }

    [Fact]
    public void End_WhilePressed_ReturnsFalse()
    {
        DragSession session = Begun();

        Assert.False(session.End());
        Assert.Equal(DragPhase.None, session.Phase);
    }

    [Fact]
    public void Move_BeyondThreshold_StartsDragging_AndKeepsFollowingNearStart()
    {
        DragSession session = Begun();

        DragMove? move = session.Move(new Point(150, 130), Threshold, Threshold);
        DragMove? back = session.Move(Start, Threshold, Threshold);

        Assert.Equal(new Rectangle(130, 110, 64, 64), move?.Rect);
        Assert.Null(move?.Monitor);
        Assert.Equal(StartRect, back?.Rect);
        Assert.Equal(DragPhase.Dragging, session.Phase);
        Assert.True(session.End());
        Assert.Equal(DragPhase.None, session.Phase);
    }

    [Fact]
    public void Move_SelectsMonitorFromLatestSnapshot()
    {
        DragSession session = Begun(Monitor(0, 96));

        Assert.Equal(96u, session.Move(new Point(150, 100), Threshold, Threshold)?.Monitor?.DpiX);
        session.UpdateMonitors([Monitor(0, 144)]);
        Assert.Equal(144u, session.Move(new Point(160, 100), Threshold, Threshold)?.Monitor?.DpiX);
    }

    [Fact]
    public void Rebase_MovesOriginToGivenCursorAndRect()
    {
        DragSession session = Begun();
        session.Move(new Point(150, 100), Threshold, Threshold);

        session.Rebase(new Point(200, 200), new Rectangle(10, 20, 96, 96));

        Assert.Equal(new Rectangle(15, 27, 96, 96), session.Move(new Point(205, 207), Threshold, Threshold)?.Rect);
    }
}
