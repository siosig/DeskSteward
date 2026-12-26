using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using WindowsMetrics.Models.Overlays;

namespace WindowsMetrics.Tests.Overlays;

/// <summary>Guards that the embedded default background image is present and keeps its transparency.</summary>
public sealed class EmbeddedImageTests
{
    private const string ResourceName = "WindowsMetrics.Assets.ime-on-background.png";
    private const int TargetSize = 128;

    // Tolerance for GDI+ resampling.
    private const byte NearTransparentMaxAlpha = 5;
    private const byte NearOpaqueMinAlpha = 250;

    [Fact]
    public void EmbeddedResource_IsRegisteredInMainAssembly()
    {
        string[] names = typeof(BackgroundImageLayout).Assembly.GetManifestResourceNames();

        Assert.Contains(ResourceName, names);
    }

    [Fact]
    public void ResizedTo128_HasRequestedDimensions()
    {
        using Bitmap resized = LoadAndResizeTo128();

        Assert.Equal(TargetSize, resized.Width);
        Assert.Equal(TargetSize, resized.Height);
    }

    [Fact]
    public void ResizedTo128_CornersAreNearTransparent()
    {
        using Bitmap resized = LoadAndResizeTo128();

        AssertNearTransparent(resized.GetPixel(0, 0));
        AssertNearTransparent(resized.GetPixel(TargetSize - 1, 0));
        AssertNearTransparent(resized.GetPixel(0, TargetSize - 1));
        AssertNearTransparent(resized.GetPixel(TargetSize - 1, TargetSize - 1));
    }

    [Fact]
    public void ResizedTo128_CenterIsNearOpaque()
    {
        using Bitmap resized = LoadAndResizeTo128();

        Color center = resized.GetPixel(TargetSize / 2, TargetSize / 2);
        Assert.True(center.A >= NearOpaqueMinAlpha, $"center alpha={center.A}, expected >= {NearOpaqueMinAlpha}");
    }

    private static void AssertNearTransparent(Color pixel) =>
        Assert.True(pixel.A <= NearTransparentMaxAlpha, $"corner alpha={pixel.A}, expected <= {NearTransparentMaxAlpha}");

    // The caller disposes of the result.
    private static Bitmap LoadAndResizeTo128()
    {
        Assembly assembly = typeof(BackgroundImageLayout).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' was not found.");
        using var source = Image.FromStream(stream);

        var resized = new Bitmap(TargetSize, TargetSize, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(resized))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, new Rectangle(0, 0, TargetSize, TargetSize));
        }
        return resized;
    }
}
