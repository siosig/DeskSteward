using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Infrastructure.Overlays;

using Color = System.Drawing.Color;

/// <summary>
/// Loads the background image and draws it with contain fit: the user-specified file first, then the embedded
/// default image, then nothing. It has no cache; the caller decides when to reload.
/// </summary>
public static class BackgroundImageSource
{
    private const string ResourceName = "WindowsMetrics.Assets.ime-on-background.png";

    /// <summary>
    /// Returns a new <see cref="PixelFormat.Format32bppPArgb"/> bitmap owned by the caller, or null if the size is
    /// not positive or neither image can be decoded. Does not throw for a bad image.
    /// </summary>
    /// <param name="imagePath">User-specified image file. Empty or whitespace means the default image.</param>
    /// <param name="width">Width of the output (physical px).</param>
    /// <param name="height">Height of the output (physical px).</param>
    public static Bitmap? Load(string imagePath, int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        return TryLoadUserImage(imagePath, width, height) ?? TryLoadEmbeddedDefaultImage(width, height);
    }

    // Image.FromFile is not used, so that the file is not kept locked. The stream must outlive the Image.
    private static Bitmap? TryLoadUserImage(string imagePath, int width, int height)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return null;
        }

        try
        {
            byte[] bytes = File.ReadAllBytes(imagePath);
            using var stream = new MemoryStream(bytes);
            using var source = Image.FromStream(stream);
            return ComposeContainFit(source, width, height);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                        or ArgumentException or InvalidOperationException
                                        or ExternalException or OutOfMemoryException)
        {
            // GDI+ also reports invalid image data as OutOfMemoryException.
            FeatureLog.Display.Warning(
                ex,
                "BackgroundImageSource: failed to load or decode the user-specified image '{ImagePath}'. Falling back to the default image.",
                imagePath);
            return null;
        }
    }

    private static Bitmap? TryLoadEmbeddedDefaultImage(int width, int height)
    {
        try
        {
            Assembly assembly = typeof(BackgroundImageSource).Assembly;
            using Stream? stream = assembly.GetManifestResourceStream(ResourceName);
            if (stream is null)
            {
                FeatureLog.Display.Warning("BackgroundImageSource: embedded resource '{ResourceName}' was not found.", ResourceName);
                return null;
            }

            using var source = Image.FromStream(stream);
            return ComposeContainFit(source, width, height);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException
                                        or ExternalException or OutOfMemoryException)
        {
            FeatureLog.Display.Warning(ex, "BackgroundImageSource: failed to decode the bundled default image.");
            return null;
        }
    }

    // Draws the source at the center, keeping its aspect ratio. The rest stays transparent.
    private static Bitmap ComposeContainFit(Image source, int width, int height)
    {
        double scale = Math.Min((double)width / source.Width, (double)height / source.Height);
        int destWidth = (int)Math.Round(source.Width * scale);
        int destHeight = (int)Math.Round(source.Height * scale);
        int destX = (width - destWidth) / 2;
        int destY = (height - destHeight) / 2;

        // UpdateLayeredWindow(AC_SRC_ALPHA) requires premultiplied alpha.
        var result = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(result))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, new Rectangle(destX, destY, destWidth, destHeight));
        }
        return result;
    }
}
