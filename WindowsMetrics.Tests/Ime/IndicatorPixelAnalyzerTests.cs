using WindowsMetrics.Models.Ime;

namespace WindowsMetrics.Tests.Ime;

public class IndicatorPixelAnalyzerTests
{
    // Size that makes the inner area (50 - 5*2) * (36 - 3 - 8) = 1000 pixels.
    private const int Width = 50;
    private const int Height = 36;
    private const int Stride = Width * 4;

    private static byte[] Image(byte background)
    {
        byte[] pixels = new byte[Stride * Height];
        Array.Fill(pixels, background);
        return pixels;
    }

    private static void SetGray(byte[] pixels, int x, int y, byte value) =>
        pixels.AsSpan((y * Stride) + (x * 4), 3).Fill(value);

    private static void FillInner(byte[] pixels, int count, byte value)
    {
        for (int i = 0; i < count; i++)
        {
            SetGray(pixels, 5 + (i % 40), 3 + (i / 40), value);
        }
    }

    private static bool HasText(byte[] pixels) => IndicatorPixelAnalyzer.HasText(pixels, Width, Height, Stride);

    [Theory]
    [InlineData(85, false)]
    [InlineData(86, true)]
    public void HasText_RatioMustExceedThreshold(int textPixels, bool expected)
    {
        byte[] pixels = Image(0);
        FillInner(pixels, textPixels, 255);

        Assert.Equal(expected, HasText(pixels));
    }

    [Theory]
    [InlineData(130, false)]
    [InlineData(131, true)]
    [InlineData(70, false)]
    [InlineData(69, true)]
    public void HasText_BrightnessDifferenceMustExceed30(byte value, bool expected)
    {
        byte[] pixels = Image(100);
        FillInner(pixels, 1000, value);

        Assert.Equal(expected, HasText(pixels));
    }

    [Fact]
    public void HasText_IgnoresMarginsOutsideInnerArea()
    {
        byte[] pixels = Image(0);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                // Brightens only the top 3 rows and the 3 lower rows that are not part of the background samples.
                if (y < 3 || (y >= Height - 8 && y < Height - 5 && x >= 5 && x < Width - 5))
                {
                    SetGray(pixels, x, y, 255);
                }
            }
        }

        Assert.False(HasText(pixels));
    }

    [Theory]
    [InlineData(10, 36)]
    [InlineData(50, 11)]
    [InlineData(50, 1)]
    public void HasText_NoInnerOrBackgroundPixels_ReturnsFalse(int width, int height) =>
        Assert.False(IndicatorPixelAnalyzer.HasText(new byte[width * height * 4], width, height, width * 4));
}
