using System.Drawing;
using WindowsMetrics.Models.Overlays;

namespace WindowsMetrics.Tests.Overlays;

public sealed class ColorHelperTests
{
    // Fallback color for invalid input (same value as ColorHelper.GrayFallback).
    private static readonly Color Gray = Color.FromArgb(255, 128, 128, 128);

    // ============================================================
    // ParseColor — #RRGGBB format
    // ============================================================

    [Theory]
    [InlineData("#FF0000", 255, 255, 0, 0)]
    [InlineData("#00FF00", 255, 0, 255, 0)]
    [InlineData("#0000FF", 255, 0, 0, 255)]
    [InlineData("#FFFFFF", 255, 255, 255, 255)]
    [InlineData("#000000", 255, 0, 0, 0)]
    public void ParseColor_RRGGBB_MatchesExpectedArgb(string hex, byte a, byte r, byte g, byte b) => Assert.Equal(Color.FromArgb(a, r, g, b), ColorHelper.ParseColor(hex));

    // ============================================================
    // ParseColor — #RGB format
    // ============================================================

    [Theory]
    [InlineData("#F00", 255, 255, 0, 0)]
    [InlineData("#0F0", 255, 0, 255, 0)]
    public void ParseColor_RGB_MatchesExpectedArgb(string hex, byte a, byte r, byte g, byte b) => Assert.Equal(Color.FromArgb(a, r, g, b), ColorHelper.ParseColor(hex));

    // ============================================================
    // ParseColor — #AARRGGBB format
    // ============================================================

    [Fact]
    public void ParseColor_AARRGGBB_SemiTransparentRed()
    {
        Color c = ColorHelper.ParseColor("#80FF0000");
        Assert.Equal(0x80, c.A);
        Assert.Equal(255, c.R);
        Assert.Equal(0, c.G);
        Assert.Equal(0, c.B);
    }

    [Fact]
    public void ParseColor_AARRGGBB_OpaqueWhite() => Assert.Equal(Color.FromArgb(255, 255, 255, 255), ColorHelper.ParseColor("#FFFFFFFF"));

    // ============================================================
    // ParseColor — invalid input → gray
    // ============================================================

    [Fact]
    public void ParseColor_Null_ReturnsGray() =>
        // InlineData(null) for a string? parameter can make single-argument resolution of params object[] ambiguous, so
        // only the null case is split into a dedicated Fact.
        Assert.Equal(Gray, ColorHelper.ParseColor(null));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("#ZZZZZZ")]
    [InlineData("#12345")]
    public void ParseColor_InvalidInput_ReturnsGray(string hex) => Assert.Equal(Gray, ColorHelper.ParseColor(hex));

    // ============================================================
    // ToRgbHex / ToArgbHex
    // ============================================================

    [Fact]
    public void ToRgbHex_Black() => Assert.Equal("#000000", ColorHelper.ToRgbHex(Color.FromArgb(255, 0, 0, 0)));

    [Fact]
    public void ToRgbHex_White() => Assert.Equal("#FFFFFF", ColorHelper.ToRgbHex(Color.FromArgb(255, 255, 255, 255)));

    [Fact]
    public void ToRgbHex_RoundTrip()
    {
        Color orig = ColorHelper.ParseColor("#3B82F6");
        string hex = ColorHelper.ToRgbHex(orig);
        Color parsed = ColorHelper.ParseColor(hex);

        Assert.Equal("#3B82F6", hex);
        Assert.Equal(orig.R, parsed.R);
        Assert.Equal(orig.G, parsed.G);
        Assert.Equal(orig.B, parsed.B);
    }

    [Fact]
    public void ToArgbHex_RoundTrip()
    {
        Color orig = ColorHelper.ParseColor("#80FF0000");
        string hex = ColorHelper.ToArgbHex(orig);
        Color parsed = ColorHelper.ParseColor(hex);

        Assert.Equal("#80FF0000", hex);
        Assert.Equal(orig.A, parsed.A);
        Assert.Equal(orig.R, parsed.R);
        Assert.Equal(orig.G, parsed.G);
        Assert.Equal(orig.B, parsed.B);
    }

    // ============================================================
    // IsValidHexColor
    // ============================================================

    [Theory]
    [InlineData("#FF0000")]
    [InlineData("#F00")]
    [InlineData("#80FF0000")]
    [InlineData("#F00F")]
    [InlineData("FF0000")] // Accepted without # too
    public void IsValidHexColor_Valid_ReturnsTrue(string hex) => Assert.True(ColorHelper.IsValidHexColor(hex));

    [Fact]
    public void IsValidHexColor_Null_ReturnsFalse() => Assert.False(ColorHelper.IsValidHexColor(null));

    [Theory]
    [InlineData("#ZZZZZZ")]
    [InlineData("#12345")]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidHexColor_Invalid_ReturnsFalse(string hex) => Assert.False(ColorHelper.IsValidHexColor(hex));
}
