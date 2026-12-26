using System.Drawing;
using WindowsMetrics.Models.Overlays;

namespace WindowsMetrics.Tests.Overlays;

public sealed class BackgroundImageLayoutTests
{
    // ---- Constants (128 logical px square, 16 logical px margin) ----

    [Fact]
    public void Constants_MatchSpec()
    {
        Assert.Equal(128, BackgroundImageLayout.DefaultLogicalSize);
        Assert.Equal(16, BackgroundImageLayout.DefaultLogicalMargin);
    }

    // ---- Table of expected placements + short-side selection rule ----

    [Theory]
    // workLeft, workTop, workRight, workBottom, dpi, expLeft, expTop, expRight, expBottom
    [InlineData(0, 0, 1920, 1080, 96u, 1776, 16, 1904, 144)]      // Full HD 100%
    [InlineData(0, 0, 1920, 1080, 144u, 1704, 24, 1896, 216)]     // Full HD 150%
    [InlineData(0, 0, 3840, 2160, 192u, 3552, 32, 3808, 288)]     // 4K 200%
    [InlineData(0, 48, 1920, 1080, 96u, 1776, 64, 1904, 192)]     // Taskbar at the top
    [InlineData(0, 0, 1856, 1080, 96u, 1712, 16, 1840, 144)]      // Taskbar on the right
    [InlineData(-2560, 0, 0, 1440, 96u, -144, 16, -16, 144)]      // Primary at negative coordinates
    [InlineData(0, 0, 100, 100, 96u, 16, 16, 84, 84)]             // Tiny (shrunk on both sides)
    [InlineData(0, 0, 1920, 100, 96u, 1836, 16, 1904, 84)]        // Wide but short (height decides)
    [InlineData(0, 0, 100, 1080, 96u, 16, 16, 84, 84)]            // Tall but narrow (width decides)
    [InlineData(0, 0, 20, 20, 96u, 3, 16, 4, 17)]                 // Smaller than the margin → fixed to size=1
    public void Compute_MatchesDataModelExpectedRect(
        int workLeft, int workTop, int workRight, int workBottom, uint dpi,
        int expLeft, int expTop, int expRight, int expBottom)
    {
        var work = Rectangle.FromLTRB(workLeft, workTop, workRight, workBottom);
        var expected = Rectangle.FromLTRB(expLeft, expTop, expRight, expBottom);

        Rectangle actual = BackgroundImageLayout.Compute(work, dpi);

        Assert.Equal(expected, actual);
        AssertWithin(actual, work);
    }

    [Fact]
    public void Compute_DpiZero_TreatedAs96()
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);

        Rectangle atZero = BackgroundImageLayout.Compute(work, 0);
        Rectangle at96 = BackgroundImageLayout.Compute(work, 96);

        Assert.Equal(Rectangle.FromLTRB(1776, 16, 1904, 144), atZero);
        Assert.Equal(at96, atZero);
    }

    // ---- Overriding the default arguments ----

    [Theory]
    // dpi, logicalSize, logicalMargin, expLeft, expTop, expRight, expBottom
    [InlineData(96u, 64, 8, 1848, 8, 1912, 72)]     // 64 logical px square, margin 8 @ 96 dpi
    [InlineData(192u, 64, 8, 1776, 16, 1904, 144)]  // 64/8 @ 192 dpi is the same physical rectangle as 128/16 @ 96 dpi
    public void Compute_CustomLogicalSizeAndMargin_AreHonoredAndScaleWithDpi(
        uint dpi, int logicalSize, int logicalMargin,
        int expLeft, int expTop, int expRight, int expBottom)
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        var expected = Rectangle.FromLTRB(expLeft, expTop, expRight, expBottom);

        Rectangle actual = BackgroundImageLayout.Compute(work, dpi, logicalSize, logicalMargin);

        Assert.Equal(expected, actual);
    }

    // ---- Valid range boundaries of the background image size setting (32 to 512) ----
    // Confirms that work area clamping works correctly even at both ends of the range the user can set.

    [Theory]
    // logicalSize, expLeft, expTop, expRight, expBottom (work=FullHD 1920x1080, margin=16, dpi=96)
    [InlineData(32, 1872, 16, 1904, 48)]    // Lower bound of the range
    [InlineData(512, 1392, 16, 1904, 528)]  // Upper bound of the range (not shrunk on Full HD)
    public void Compute_HonorsNewSizeRangeBoundaries_OnTypicalDisplay(
        int logicalSize, int expLeft, int expTop, int expRight, int expBottom)
    {
        var work = Rectangle.FromLTRB(0, 0, 1920, 1080);
        var expected = Rectangle.FromLTRB(expLeft, expTop, expRight, expBottom);

        Rectangle actual = BackgroundImageLayout.Compute(work, 96, logicalSize);

        Assert.Equal(expected, actual);
        AssertWithin(actual, work);
    }

    [Fact]
    public void Compute_MaxSize512_ShrinksToFitOnSmallWorkArea()
    {
        // On a low-resolution display (e.g. 640x480), 512 logical px does not fit as is, so
        // it must be shrunk by the existing work area clamping (avail = short side - 2*margin).
        var work = Rectangle.FromLTRB(0, 0, 640, 480);

        Rectangle actual = BackgroundImageLayout.Compute(work, 96, 512);

        Assert.Equal(Rectangle.FromLTRB(176, 16, 624, 464), actual);
        AssertWithin(actual, work);
    }

    // Whether the rectangle inner fits completely within outer (confirms it is placed at the top right of the work area and does not overlap the taskbar).
    private static void AssertWithin(Rectangle inner, Rectangle outer)
    {
        Assert.True(inner.Left >= outer.Left, $"inner.Left({inner.Left}) < outer.Left({outer.Left})");
        Assert.True(inner.Top >= outer.Top, $"inner.Top({inner.Top}) < outer.Top({outer.Top})");
        Assert.True(inner.Right <= outer.Right, $"inner.Right({inner.Right}) > outer.Right({outer.Right})");
        Assert.True(inner.Bottom <= outer.Bottom, $"inner.Bottom({inner.Bottom}) > outer.Bottom({outer.Bottom})");
    }
}
