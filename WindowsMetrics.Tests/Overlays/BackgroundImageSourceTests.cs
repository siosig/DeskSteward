using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using WindowsMetrics.Infrastructure.Overlays;

namespace WindowsMetrics.Tests.Overlays;

public sealed class BackgroundImageSourceTests
{
    // Tolerance for GDI+ HighQualityBicubic edge bleeding (same as EmbeddedImageTests).
    private const byte NearTransparentMaxAlpha = 5;
    private const byte NearOpaqueMinAlpha = 250;

    private sealed class TempPngFile : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "windowsmetrics_bgimgsrc_" + Environment.ProcessId + "_" + Guid.NewGuid().ToString("N") + ".png");

        public void Dispose()
        {
            try
            {
                File.Delete(Path);
            }
            catch (IOException)
            {
                // Best effort. A failure in test cleanup does not fail the test.
            }
        }
    }

    [Fact]
    public void Load_SquareUserPng_ReturnsRequestedSizeWithOpaqueCenter()
    {
        using var temp = new TempPngFile();
        CreateSolidColorPng(temp.Path, 64, 64, Color.Red);

        Bitmap? loaded = BackgroundImageSource.Load(temp.Path, 128, 128);

        Assert.NotNull(loaded);
        using Bitmap result = loaded!;

        Assert.Equal(128, result.Width);
        Assert.Equal(128, result.Height);

        Color center = result.GetPixel(64, 64);
        Assert.True(center.A >= NearOpaqueMinAlpha, $"center alpha={center.A}, expected >= {NearOpaqueMinAlpha}");
    }

    [Fact]
    public void Load_NonSquareUserPng_ContainFitsWithTransparentMarginsAndNoDistortion()
    {
        // 400x200 into 128x128: the image occupies y=32-95, so y=10 and y=120 stay transparent.
        using var temp = new TempPngFile();
        CreateSolidColorPng(temp.Path, 400, 200, Color.Blue);

        Bitmap? loaded = BackgroundImageSource.Load(temp.Path, 128, 128);

        Assert.NotNull(loaded);
        using Bitmap result = loaded!;

        Assert.Equal(128, result.Width);
        Assert.Equal(128, result.Height);

        Color center = result.GetPixel(64, 64);
        Assert.True(center.A >= NearOpaqueMinAlpha, $"center alpha={center.A}, expected >= {NearOpaqueMinAlpha}");

        Color topMargin = result.GetPixel(64, 10);
        Color bottomMargin = result.GetPixel(64, 120);
        Assert.True(topMargin.A <= NearTransparentMaxAlpha, $"top margin alpha={topMargin.A}, expected <= {NearTransparentMaxAlpha}");
        Assert.True(bottomMargin.A <= NearTransparentMaxAlpha, $"bottom margin alpha={bottomMargin.A}, expected <= {NearTransparentMaxAlpha}");
    }

    [Fact]
    public void Load_EmptyImagePath_FallsBackToEmbeddedDefaultImage()
    {
        Bitmap? loaded = BackgroundImageSource.Load(string.Empty, 128, 128);

        Assert.NotNull(loaded);
        using Bitmap result = loaded!;

        Assert.Equal(128, result.Width);
        Assert.Equal(128, result.Height);

        Color center = result.GetPixel(64, 64);
        Assert.True(center.A >= NearOpaqueMinAlpha, $"center alpha={center.A}, expected >= {NearOpaqueMinAlpha}");

        Color corner = result.GetPixel(0, 0);
        Assert.True(corner.A <= NearTransparentMaxAlpha, $"corner alpha={corner.A}, expected <= {NearTransparentMaxAlpha}");
    }

    [Fact]
    public void Load_WhitespaceOnlyImagePath_FallsBackToEmbeddedDefaultImage()
    {
        Bitmap? loaded = BackgroundImageSource.Load("   ", 128, 128);

        Assert.NotNull(loaded);
        using Bitmap result = loaded!;
        Assert.Equal(128, result.Width);
        Assert.Equal(128, result.Height);
    }

    [Fact]
    public void Load_NonexistentFilePath_FallsBackToEmbeddedDefaultImageWithoutThrowing()
    {
        string nonexistentPath = Path.Combine(
            Path.GetTempPath(), "windowsmetrics_bgimgsrc_missing_" + Guid.NewGuid().ToString("N") + ".png");

        Bitmap? loaded = BackgroundImageSource.Load(nonexistentPath, 128, 128);

        Assert.NotNull(loaded);
        using Bitmap result = loaded!;
        Assert.Equal(128, result.Width);
        Assert.Equal(128, result.Height);
        Color center = result.GetPixel(64, 64);
        Assert.True(center.A >= NearOpaqueMinAlpha, $"center alpha={center.A}, expected >= {NearOpaqueMinAlpha}");
    }

    [Fact]
    public void Load_CorruptFile_FallsBackToEmbeddedDefaultImageWithoutThrowing()
    {
        using var temp = new TempPngFile();
        File.WriteAllBytes(temp.Path, [0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07]);

        Bitmap? loaded = BackgroundImageSource.Load(temp.Path, 128, 128);

        Assert.NotNull(loaded);
        using Bitmap result = loaded!;
        Assert.Equal(128, result.Width);
        Assert.Equal(128, result.Height);
    }

    [Theory]
    [InlineData(0, 128)]
    [InlineData(128, 0)]
    [InlineData(-1, 128)]
    public void Load_NonPositiveWidthOrHeight_ReturnsNull(int width, int height)
    {
        Bitmap? loaded = BackgroundImageSource.Load(string.Empty, width, height);

        Assert.Null(loaded);
    }

    private static void CreateSolidColorPng(string path, int width, int height, Color color)
    {
        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(color);
        }
        bitmap.Save(path, ImageFormat.Png);
    }
}
