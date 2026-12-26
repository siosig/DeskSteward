using System.Drawing;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Screens;

namespace WindowsMetrics.Tests.Overlays;

public sealed class BackgroundImagePlacementTests
{
    // ============================================================
    // Resolve: when position == null, exactly matches BackgroundImageLayout.Compute (does not change the position of an unmoved image)
    // ============================================================

    [Theory]
    [InlineData(96u)]
    [InlineData(120u)]
    [InlineData(144u)]
    [InlineData(192u)]
    public void Resolve_NullPosition_MatchesBackgroundImageLayoutCompute_AcrossDpi(uint dpi)
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        MonitorInfo primary = Mon(work: work, isPrimary: true, dpi: dpi, devicePath: "PRIMARY");
        MonitorInfo[] monitors = [primary];

        Rectangle expected = BackgroundImageLayout.Compute(primary.WorkRect, primary.DpiX, BackgroundImageLayout.DefaultLogicalSize, BackgroundImageLayout.DefaultLogicalMargin);
        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve(monitors, null, BackgroundImageLayout.DefaultLogicalSize, BackgroundImageLayout.DefaultLogicalMargin);

        Assert.NotNull(result);
        Assert.Equal(expected, result!.Rect);
        Assert.Equal(primary, result.Monitor);
        Assert.False(result.UsedPrimaryFallback);
    }

    [Fact]
    public void Resolve_NullPosition_MatchesCompute_WithNegativeCoordinateWorkArea()
    {
        // Assumes a multi-monitor setup with another monitor to the left of the target (the primary work area includes negative coordinates).
        // Uses the same work coordinates as the "Primary at negative coordinates" case of BackgroundImageLayoutTests.
        // Puts the primary second in the list, which also verifies that Primary() correctly searches for IsPrimary.
        MonitorInfo primary = Mon(work: Rectangle.FromLTRB(-2560, 0, 0, 1440), isPrimary: true, dpi: 96, devicePath: "PRIMARY");
        MonitorInfo secondary = Mon(work: Rectangle.FromLTRB(-5120, 0, -2560, 1440), isPrimary: false, dpi: 96, devicePath: "SECONDARY");
        MonitorInfo[] monitors = [secondary, primary];

        Rectangle expected = BackgroundImageLayout.Compute(primary.WorkRect, primary.DpiX, BackgroundImageLayout.DefaultLogicalSize, BackgroundImageLayout.DefaultLogicalMargin);
        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve(monitors, null, BackgroundImageLayout.DefaultLogicalSize, BackgroundImageLayout.DefaultLogicalMargin);

        Assert.NotNull(result);
        Assert.Equal(expected, result!.Rect);
        Assert.Equal(primary, result.Monitor);
        Assert.False(result.UsedPrimaryFallback);
    }

    // ============================================================
    // Resolve: corner coordinates, DPI scaling of distance and size, rounding
    // ============================================================

    [Theory]
    [InlineData(BackgroundImageAnchor.TopLeft, 24, 16)]
    [InlineData(BackgroundImageAnchor.TopRight, 1768, 16)]
    [InlineData(BackgroundImageAnchor.BottomLeft, 24, 936)]
    [InlineData(BackgroundImageAnchor.BottomRight, 1768, 936)]
    public void Resolve_DetectsCorrectCornerCoordinates(BackgroundImageAnchor anchor, int expX, int expY)
    {
        MonitorInfo monitor = Mon(work: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, dpi: 96, devicePath: "MON-1");
        var position = new BackgroundImagePosition("MON-1", anchor, 24.0, 16.0);

        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve([monitor], position, 128, 16);

        Assert.NotNull(result);
        Assert.Equal(new Rectangle(expX, expY, 128, 128), result!.Rect);
        Assert.False(result.UsedPrimaryFallback);
    }

    [Theory]
    [InlineData(96u, 24, 16, 128)]
    [InlineData(144u, 36, 24, 192)]
    [InlineData(192u, 48, 32, 256)]
    public void Resolve_ScalesDistanceAndSizeWithDpi(uint dpi, int expX, int expY, int expSize)
    {
        MonitorInfo monitor = Mon(work: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, dpi: dpi, devicePath: "MON-1");
        var position = new BackgroundImagePosition("MON-1", BackgroundImageAnchor.TopLeft, 24.0, 16.0);

        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve([monitor], position, 128, 16);

        Assert.NotNull(result);
        Assert.Equal(new Rectangle(expX, expY, expSize, expSize), result!.Rect);
    }

    [Fact]
    public void Resolve_RoundsPhysicalOffset_AwayFromZero_AtExactHalf()
    {
        // offsetX=1.0 logical px, dpi=48 (50%): 1.0*48/96=0.5, an exact midpoint.
        // 0.5 is exactly representable in binary, so AwayFromZero (→1; ToEven would give →0) can be verified without worrying about rounding error.
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        MonitorInfo monitor = Mon(work: work, isPrimary: true, dpi: 48, devicePath: "MON-1");
        var position = new BackgroundImagePosition("MON-1", BackgroundImageAnchor.TopLeft, 1.0, 0.0);

        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve([monitor], position, 128, 16);

        Assert.NotNull(result);
        Assert.Equal(new Rectangle(1, 0, 64, 64), result!.Rect);
    }

    [Fact]
    public void Resolve_MonitorDpiZero_TreatedAs96()
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        MonitorInfo monitorZero = Mon(work: work, isPrimary: true, dpi: 0, devicePath: "MON-1");
        MonitorInfo monitor96 = Mon(work: work, isPrimary: true, dpi: 96, devicePath: "MON-1");
        var position = new BackgroundImagePosition("MON-1", BackgroundImageAnchor.TopLeft, 24.0, 16.0);

        BackgroundImagePlacement.PlacementResult? resultZero = BackgroundImagePlacement.Resolve([monitorZero], position, 128, 16);
        BackgroundImagePlacement.PlacementResult? result96 = BackgroundImagePlacement.Resolve([monitor96], position, 128, 16);

        Assert.NotNull(resultZero);
        Assert.NotNull(result96);
        Assert.Equal(result96!.Rect, resultZero!.Rect);
    }

    [Fact]
    public void Resolve_PreservesOffsetFromAnchorCorner_AcrossDifferentWorkAreaSizes()
    {
        // Anchored at BottomRight: the distance from the right and bottom edges must be constant regardless of the work area size (resolution).
        var position = new BackgroundImagePosition("MON-1", BackgroundImageAnchor.BottomRight, 24.0, 16.0);

        MonitorInfo small = Mon(work: Rectangle.FromLTRB(0, 0, 1280, 720), isPrimary: true, dpi: 96, devicePath: "MON-1");
        MonitorInfo large = Mon(work: Rectangle.FromLTRB(0, 0, 3840, 2160), isPrimary: true, dpi: 96, devicePath: "MON-1");

        BackgroundImagePlacement.PlacementResult? resultSmall = BackgroundImagePlacement.Resolve([small], position, 128, 16);
        BackgroundImagePlacement.PlacementResult? resultLarge = BackgroundImagePlacement.Resolve([large], position, 128, 16);

        Assert.NotNull(resultSmall);
        Assert.NotNull(resultLarge);

        int distRightSmall = small.WorkRect.Right - resultSmall!.Rect.Right;
        int distBottomSmall = small.WorkRect.Bottom - resultSmall.Rect.Bottom;
        int distRightLarge = large.WorkRect.Right - resultLarge!.Rect.Right;
        int distBottomLarge = large.WorkRect.Bottom - resultLarge.Rect.Bottom;

        Assert.Equal(24, distRightSmall);
        Assert.Equal(16, distBottomSmall);
        Assert.Equal(distRightSmall, distRightLarge);
        Assert.Equal(distBottomSmall, distBottomLarge);
    }

    // ============================================================
    // Resolve: fallback when the monitor does not match, case-insensitive matching
    // ============================================================

    [Fact]
    public void Resolve_UnknownMonitorId_FallsBackToPrimary()
    {
        MonitorInfo primary = Mon(work: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, devicePath: "PRIMARY-ID");
        MonitorInfo other = Mon(work: Rectangle.FromLTRB(1920, 0, 3840, 1080), isPrimary: false, devicePath: "OTHER-ID");
        var position = new BackgroundImagePosition("NON-EXISTENT-ID", BackgroundImageAnchor.TopLeft, 24.0, 16.0);

        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve([other, primary], position, 128, 16);

        Assert.NotNull(result);
        Assert.Equal(primary, result!.Monitor);
        Assert.True(result.UsedPrimaryFallback);
    }

    [Fact]
    public void Resolve_EmptyMonitorId_FallsBackToPrimary()
    {
        MonitorInfo primary = Mon(work: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, devicePath: "PRIMARY-ID");
        var position = new BackgroundImagePosition("", BackgroundImageAnchor.TopLeft, 24.0, 16.0);

        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve([primary], position, 128, 16);

        Assert.NotNull(result);
        Assert.Equal(primary, result!.Monitor);
        Assert.True(result.UsedPrimaryFallback);
    }

    [Fact]
    public void Resolve_MonitorIdMatch_IsCaseInsensitive()
    {
        MonitorInfo primary = Mon(work: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, devicePath: "Primary-ID");
        MonitorInfo target = Mon(work: Rectangle.FromLTRB(1920, 0, 3840, 1080), isPrimary: false, devicePath: "TARGET-ID");
        var position = new BackgroundImagePosition("target-id", BackgroundImageAnchor.TopLeft, 0.0, 0.0);

        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve([primary, target], position, 128, 16);

        Assert.NotNull(result);
        Assert.Equal(target, result!.Monitor);
        Assert.False(result.UsedPrimaryFallback);
    }

    // ============================================================
    // Resolve: the resulting rectangle is completely contained in Monitor.WorkRect
    // ============================================================

    [Fact]
    public void Resolve_LargeOffset_ClampsWithinWorkRect()
    {
        MonitorInfo monitor = Mon(work: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, devicePath: "MON-1");
        var position = new BackgroundImagePosition("MON-1", BackgroundImageAnchor.BottomRight, 100000.0, 100000.0);

        BackgroundImagePlacement.PlacementResult? result = BackgroundImagePlacement.Resolve([monitor], position, 128, 16);

        Assert.NotNull(result);
        AssertWithin(result!.Rect, monitor.WorkRect);
    }

    // ============================================================
    // SizeFor
    // ============================================================

    [Theory]
    [InlineData(96u, 128, 128)]  // 100%: as is
    [InlineData(192u, 128, 256)] // 200%: doubled
    [InlineData(0u, 128, 128)]   // DPI=0 is treated as 96
    public void SizeFor_ScalesWithDpi_OnLargeWorkArea(uint dpi, int logicalSize, int expected)
    {
        MonitorInfo monitor = Mon(work: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, dpi: dpi);

        int actual = BackgroundImagePlacement.SizeFor(monitor, logicalSize);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void SizeFor_ShrinksToFitSmallWorkArea()
    {
        // Unlike BackgroundImageLayout.Compute, SizeFor does not subtract the margin, so
        // the short side (60) is the upper limit as is.
        MonitorInfo monitor = Mon(work: Rectangle.FromLTRB(0, 0, 100, 60), isPrimary: true, dpi: 96);

        int actual = BackgroundImagePlacement.SizeFor(monitor, 128);

        Assert.Equal(60, actual);
    }

    [Fact]
    public void SizeFor_NeverGoesBelowOne()
    {
        MonitorInfo monitor = Mon(work: Rectangle.FromLTRB(0, 0, 0, 0), isPrimary: true, dpi: 96);

        int actual = BackgroundImagePlacement.SizeFor(monitor, 128);

        Assert.Equal(1, actual);
    }

    // ============================================================
    // SelectMonitor
    // ============================================================

    [Fact]
    public void SelectMonitor_PicksLargestOverlap()
    {
        MonitorInfo m1 = Mon(monitorRect: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, deviceName: "M1");
        MonitorInfo m2 = Mon(monitorRect: Rectangle.FromLTRB(1920, 0, 3840, 1080), isPrimary: false, deviceName: "M2");
        MonitorInfo m3 = Mon(monitorRect: Rectangle.FromLTRB(3840, 0, 5760, 1080), isPrimary: false, deviceName: "M3");
        var rect = Rectangle.FromLTRB(1800, 0, 2800, 1000); // Overlaps m1 by 120x1000 and m2 by 880x1000

        MonitorInfo? selected = BackgroundImagePlacement.SelectMonitor([m1, m2, m3], rect);

        Assert.Equal(m2, selected);
    }

    [Fact]
    public void SelectMonitor_TiedOverlapArea_PrefersPrimary()
    {
        MonitorInfo m1 = Mon(monitorRect: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, deviceName: "M1");
        MonitorInfo m2 = Mon(monitorRect: Rectangle.FromLTRB(1920, 0, 3840, 1080), isPrimary: false, deviceName: "M2");
        var rect = Rectangle.FromLTRB(1720, 0, 2120, 1000); // Overlaps both monitors symmetrically by 200x1000 each

        // Puts the non-primary m2 first in enumeration order to verify that "primary first" is not a side effect of "enumeration order first".
        MonitorInfo? selected = BackgroundImagePlacement.SelectMonitor([m2, m1], rect);

        Assert.Equal(m1, selected);
    }

    [Fact]
    public void SelectMonitor_TiedOverlapArea_NoPrimary_PrefersFirstInEnumerationOrder()
    {
        MonitorInfo mA = Mon(monitorRect: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: false, deviceName: "A");
        MonitorInfo mB = Mon(monitorRect: Rectangle.FromLTRB(1920, 0, 3840, 1080), isPrimary: false, deviceName: "B");
        var rect = Rectangle.FromLTRB(1720, 0, 2120, 1000);

        MonitorInfo? selected = BackgroundImagePlacement.SelectMonitor([mA, mB], rect);

        Assert.Equal(mA, selected);
    }

    [Fact]
    public void SelectMonitor_NoIntersection_PicksNearest()
    {
        MonitorInfo m1 = Mon(monitorRect: Rectangle.FromLTRB(0, 0, 1920, 1080), isPrimary: true, deviceName: "M1");
        MonitorInfo m2 = Mon(monitorRect: Rectangle.FromLTRB(3000, 0, 4920, 1080), isPrimary: false, deviceName: "M2");
        var rect = Rectangle.FromLTRB(2000, 2000, 2100, 2100); // Overlaps neither

        MonitorInfo? selected = BackgroundImagePlacement.SelectMonitor([m1, m2], rect);

        Assert.Equal(m1, selected);
    }

    [Fact]
    public void SelectMonitor_NoIntersection_TiedDistance_PrefersPrimary()
    {
        MonitorInfo m1 = Mon(monitorRect: Rectangle.FromLTRB(-2000, 0, -100, 1000), isPrimary: true, deviceName: "M1");
        MonitorInfo m2 = Mon(monitorRect: Rectangle.FromLTRB(100, 0, 2000, 1000), isPrimary: false, deviceName: "M2");
        var rect = Rectangle.FromLTRB(-50, 2000, 50, 2100); // Center x=0 is equidistant from both m1 and m2

        MonitorInfo? selected = BackgroundImagePlacement.SelectMonitor([m2, m1], rect);

        Assert.Equal(m1, selected);
    }

    [Fact]
    public void SelectMonitor_EmptyMonitors_ReturnsNull() => Assert.Null(BackgroundImagePlacement.SelectMonitor([], new Rectangle(0, 0, 128, 128)));

    // ============================================================
    // Commit: the resulting rectangle is contained in Monitor.WorkRect, IdentityKey, offsets are 0 or greater
    // ============================================================

    [Fact]
    public void Commit_TopLeftDrop_ProducesExpectedPositionAndIdentityKeyFallback()
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        // Also confirms that DeviceName becomes the IdentityKey when DevicePath is empty.
        MonitorInfo monitor = Mon(monitorRect: work, work: work, isPrimary: true, dpi: 96, deviceName: "DISPLAY1", devicePath: "");
        var dropRect = new Rectangle(100, 50, 128, 128);

        BackgroundImagePlacement.CommitResult? result = BackgroundImagePlacement.Commit([monitor], dropRect);

        Assert.NotNull(result);
        Assert.Equal(new Rectangle(100, 50, 128, 128), result!.Rect);
        Assert.Equal("DISPLAY1", result.Position.MonitorId);
        Assert.Equal(BackgroundImageAnchor.TopLeft, result.Position.Anchor);
        Assert.Equal(100.0, result.Position.OffsetX);
        Assert.Equal(50.0, result.Position.OffsetY);
        Assert.True(result.Position.OffsetX >= 0);
        Assert.True(result.Position.OffsetY >= 0);
        AssertWithin(result.Rect, monitor.WorkRect);
    }

    [Fact]
    public void Commit_UsesDevicePath_OverDeviceName_WhenBothPresent()
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        MonitorInfo monitor = Mon(monitorRect: work, work: work, isPrimary: true, deviceName: "\\\\.\\DISPLAY1", devicePath: "DEVICE-PATH-ID");
        var dropRect = new Rectangle(0, 0, 128, 128);

        BackgroundImagePlacement.CommitResult? result = BackgroundImagePlacement.Commit([monitor], dropRect);

        Assert.NotNull(result);
        Assert.Equal("DEVICE-PATH-ID", result!.Position.MonitorId);
    }

    [Fact]
    public void Commit_CenterTie_ResolvesToTopRight()
    {
        // The case where both x+size/2 and y+size/2 exactly match the center of work.
        // Exactly at the center it must resolve to right and top (isLeft uses <, isTop uses <=).
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        MonitorInfo monitor = Mon(monitorRect: work, work: work, isPrimary: true, devicePath: "MON-1");
        var dropRect = new Rectangle(896, 476, 128, 128);

        BackgroundImagePlacement.CommitResult? result = BackgroundImagePlacement.Commit([monitor], dropRect);

        Assert.NotNull(result);
        Assert.Equal(BackgroundImageAnchor.TopRight, result!.Position.Anchor);
    }

    [Theory]
    [InlineData(100, 50, BackgroundImageAnchor.TopLeft, 100.0, 50.0)]
    [InlineData(1700, 50, BackgroundImageAnchor.TopRight, 92.0, 50.0)]
    [InlineData(100, 900, BackgroundImageAnchor.BottomLeft, 100.0, 52.0)]
    [InlineData(1700, 900, BackgroundImageAnchor.BottomRight, 92.0, 52.0)]
    public void Commit_DetectsCorrectCornerAndOffsets(int x, int y, BackgroundImageAnchor expectedAnchor, double expOffX, double expOffY)
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        MonitorInfo monitor = Mon(monitorRect: work, work: work, isPrimary: true, devicePath: "MON-1");
        var dropRect = new Rectangle(x, y, 128, 128);

        BackgroundImagePlacement.CommitResult? result = BackgroundImagePlacement.Commit([monitor], dropRect);

        Assert.NotNull(result);
        Assert.Equal(new Rectangle(x, y, 128, 128), result!.Rect);
        Assert.Equal(expectedAnchor, result.Position.Anchor);
        Assert.Equal(expOffX, result.Position.OffsetX);
        Assert.Equal(expOffY, result.Position.OffsetY);
        Assert.True(result.Position.OffsetX >= 0);
        Assert.True(result.Position.OffsetY >= 0);
    }

    [Fact]
    public void Commit_DropRectLargerThanWorkArea_ShrinksToFit()
    {
        var work = Rectangle.FromLTRB(0, 0, 100, 60);
        MonitorInfo monitor = Mon(monitorRect: work, work: work, isPrimary: true, devicePath: "MON-1");
        var dropRect = new Rectangle(10, 10, 200, 200); // Square but much larger than work

        BackgroundImagePlacement.CommitResult? result = BackgroundImagePlacement.Commit([monitor], dropRect);

        Assert.NotNull(result);
        Assert.Equal(60, result!.Rect.Width);  // min(200, min(100,60)) = 60
        Assert.Equal(60, result.Rect.Height);
        AssertWithin(result.Rect, work);
    }

    [Fact]
    public void Commit_EmptyMonitors_ReturnsNull() => Assert.Null(BackgroundImagePlacement.Commit([], new Rectangle(0, 0, 128, 128)));

    // ============================================================
    // Round trip (restoring a committed position yields the same rectangle): when dropRect.Width == SizeFor(commitResult.Monitor, logicalSize),
    // Resolve(monitors, commitResult.Position, logicalSize, margin).Rect == commitResult.Rect
    // ============================================================

    [Theory]
    [InlineData(96u)]  // 100%
    [InlineData(120u)] // 125%
    [InlineData(144u)] // 150%
    [InlineData(168u)] // 175%
    [InlineData(192u)] // 200%
    [InlineData(384u)] // 400%
    public void CommitThenResolve_RoundTrips_ToSameRect(uint dpi)
    {
        var work = Rectangle.FromLTRB(0, 0, 3840, 2160); // Large enough that size is not shrunk even at 400%
        MonitorInfo monitor = Mon(monitorRect: work, work: work, isPrimary: true, dpi: dpi, devicePath: "MON-1");
        MonitorInfo[] monitors = [monitor];

        int size = BackgroundImagePlacement.SizeFor(monitor, 128);
        var dropRect = new Rectangle(300, 200, size, size); // dropRect.Width == SizeFor(...) (precondition of the round trip)

        BackgroundImagePlacement.CommitResult? commitResult = BackgroundImagePlacement.Commit(monitors, dropRect);
        Assert.NotNull(commitResult);

        BackgroundImagePlacement.PlacementResult? resolveResult = BackgroundImagePlacement.Resolve(monitors, commitResult!.Position, 128, 16);

        Assert.NotNull(resolveResult);
        Assert.Equal(commitResult.Rect, resolveResult!.Rect);
    }

    [Fact]
    public void CommitThenResolve_PreservesOffsetFromCorner_AcrossDifferentResolutions()
    {
        // Commits and resolves the same drop position (distance from the corner) on two monitors with different resolutions (work areas),
        // and confirms that the physical distance from the corner matches.
        var workSmall = Rectangle.FromLTRB(0, 0, 1280, 720);
        var workLarge = Rectangle.FromLTRB(0, 0, 3840, 2160);
        MonitorInfo monitorSmall = Mon(monitorRect: workSmall, work: workSmall, isPrimary: true, dpi: 96, devicePath: "MON-1");
        MonitorInfo monitorLarge = Mon(monitorRect: workLarge, work: workLarge, isPrimary: true, dpi: 96, devicePath: "MON-1");

        var dropRect = new Rectangle(40, 30, 128, 128); // The same position, (40,30) from the top-left corner

        BackgroundImagePlacement.CommitResult? commitSmall = BackgroundImagePlacement.Commit([monitorSmall], dropRect);
        BackgroundImagePlacement.CommitResult? commitLarge = BackgroundImagePlacement.Commit([monitorLarge], dropRect);

        Assert.NotNull(commitSmall);
        Assert.NotNull(commitLarge);
        Assert.Equal(commitSmall!.Position.OffsetX, commitLarge!.Position.OffsetX);
        Assert.Equal(commitSmall.Position.OffsetY, commitLarge.Position.OffsetY);
        Assert.Equal(commitSmall.Position.Anchor, commitLarge.Position.Anchor);
    }

    // ============================================================
    // Drag helpers
    // ============================================================

    [Theory]
    [InlineData(5, 0, 5, 5, false)]  // X exactly at the threshold → false
    [InlineData(0, 5, 5, 5, false)]  // Y exactly at the threshold → false
    [InlineData(6, 0, 5, 5, true)]   // X exceeds the threshold → true
    [InlineData(0, 6, 5, 5, true)]   // Y exceeds the threshold → true
    [InlineData(-6, 0, 5, 5, true)]  // true when exceeded in the negative direction too
    public void ExceedsDragThreshold_OnlyTrueWhenStrictlyExceeded(int dx, int dy, int cxDrag, int cyDrag, bool expected)
    {
        var start = new Point(100, 100);
        var current = new Point(100 + dx, 100 + dy);

        bool actual = BackgroundImagePlacement.ExceedsDragThreshold(start, current, cxDrag, cyDrag);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void FollowPointer_TranslatesByPointerDelta()
    {
        var startRect = new Rectangle(50, 60, 128, 128);
        var startCursor = new Point(200, 210);
        var cursor = new Point(230, 190); // dx=+30, dy=-20

        Rectangle result = BackgroundImagePlacement.FollowPointer(startRect, startCursor, cursor);

        Assert.Equal(new Rectangle(80, 40, 128, 128), result);
    }

    [Fact]
    public void RescaleAroundGrabPoint_KeepsRelativeGrabPointRatio_RoundingAwayFromZero()
    {
        // Makes rx=1/8=0.125 and ry=2/8=0.25 fractions that are exactly representable in binary, and
        // confirms AwayFromZero (→3; ToEven would give →2) at the exact midpoint 0.125*20=2.5.
        var rect = new Rectangle(100, 100, 8, 8);
        var cursor = new Point(101, 102);

        Rectangle result = BackgroundImagePlacement.RescaleAroundGrabPoint(rect, cursor, 20);

        Assert.Equal(new Rectangle(98, 97, 20, 20), result);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]           // Above and left of rect → ratio clamped to 0
    [InlineData(500, 500, 460, 460)]   // Below and right of rect → ratio clamped to 1
    public void RescaleAroundGrabPoint_ClampsRatioTo0And1_WhenCursorOutsideRect(int cursorX, int cursorY, int expX, int expY)
    {
        var rect = new Rectangle(100, 100, 50, 50);
        var cursor = new Point(cursorX, cursorY);

        Rectangle result = BackgroundImagePlacement.RescaleAroundGrabPoint(rect, cursor, 40);

        Assert.Equal(new Rectangle(expX, expY, 40, 40), result);
    }

    [Fact]
    public void RescaleAroundGrabPoint_ZeroSizedRect_DoesNotDivideByZero()
    {
        var rect = new Rectangle(100, 100, 0, 0);
        var cursor = new Point(150, 150);

        Rectangle result = BackgroundImagePlacement.RescaleAroundGrabPoint(rect, cursor, 40);

        // Treated as rx = ry = 0, so cursor becomes the top left of the new rectangle as is.
        Assert.Equal(new Rectangle(150, 150, 40, 40), result);
    }

    // ============================================================
    // null when monitors is empty (checked individually because the Theory groups above do not cover it for Resolve)
    // ============================================================

    [Fact]
    public void Resolve_EmptyMonitors_ReturnsNull() => Assert.Null(BackgroundImagePlacement.Resolve([], null, 128, 16));

    // ============================================================
    // Test helpers
    // ============================================================

    // Helper that concisely builds a MonitorInfo for tests. When only one of monitorRect/work is specified,
    // the same value is used for the other (SelectMonitor looks at MonitorRect and Resolve/Commit look at WorkRect, so
    // either can be omitted depending on the focus of the test).
    private static MonitorInfo Mon(
        Rectangle? monitorRect = null,
        Rectangle? work = null,
        bool isPrimary = false,
        uint dpi = 96,
        string deviceName = "",
        string devicePath = "")
    {
        Rectangle m = monitorRect ?? work ?? Rectangle.Empty;
        Rectangle w = work ?? monitorRect ?? Rectangle.Empty;
        return new MonitorInfo(m, w, isPrimary, dpi, dpi, deviceName, devicePath);
    }

    // Whether the rectangle inner fits completely within outer (same as BackgroundImageLayoutTests.AssertWithin).
    private static void AssertWithin(Rectangle inner, Rectangle outer)
    {
        Assert.True(inner.Left >= outer.Left, $"inner.Left({inner.Left}) < outer.Left({outer.Left})");
        Assert.True(inner.Top >= outer.Top, $"inner.Top({inner.Top}) < outer.Top({outer.Top})");
        Assert.True(inner.Right <= outer.Right, $"inner.Right({inner.Right}) > outer.Right({outer.Right})");
        Assert.True(inner.Bottom <= outer.Bottom, $"inner.Bottom({inner.Bottom}) > outer.Bottom({outer.Bottom})");
    }
}
