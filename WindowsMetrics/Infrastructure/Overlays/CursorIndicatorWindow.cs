using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Overlays;

namespace WindowsMetrics.Infrastructure.Overlays;

using Color = System.Drawing.Color;
using Point = System.Drawing.Point;

/// <summary>
/// Circular indicator that follows the mouse cursor, filled with the power mode color and showing the IME ON
/// character. <see cref="MoveTo"/> is called every 16ms, so it only moves the window; the bitmap is redrawn only when
/// the settings, power mode, character or DPI change.
/// </summary>
public sealed class CursorIndicatorWindow : LayeredWindow, IIndicatorWindow
{
    private const string FontFamilyName = "Yu Gothic UI";
    private const float FontSizeRatioToWindow = 0.55f;
    private const string DefaultText = "あ";

    private MouseCursorIndicatorSettings _settings = new();
    private Color _color = ColorHelper.ParseColor(PowerModeColors.GetIndicatorColorHex(PowerMode.Balanced));
    private string _imeOnText = DefaultText;
    private Point? _lastCursorPosition;
    private Bitmap? _bitmap;

    /// <summary>Applies the size, opacity and offset, and redraws.</summary>
    public void ApplySettings(MouseCursorIndicatorSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        Redraw();
    }

    /// <summary>Switches to the indicator color of the power mode and redraws.</summary>
    public void SetPowerMode(PowerMode mode)
    {
        _color = ColorHelper.ParseColor(PowerModeColors.GetIndicatorColorHex(mode));
        Redraw();
    }

    /// <summary>Sets the character at the center. Null or empty falls back to "あ".</summary>
    public void SetText(string? imeOnText)
    {
        _imeOnText = string.IsNullOrEmpty(imeOnText) ? DefaultText : imeOnText;
        Redraw();
    }

    /// <summary>Moves to the cursor position plus the offset (only while shown), without redrawing.</summary>
    public void MoveTo(Point cursorScreenPosition)
    {
        _lastCursorPosition = cursorScreenPosition;
        if (!IsShown)
        {
            return;
        }

        double dpiScale = GetDpiScale();
        Point target = ComputeScreenPosition(cursorScreenPosition, dpiScale);
        NativeMethods.SetWindowPos(
            Handle, NativeConstants.HWND_TOPMOST, target.X, target.Y, 0, 0,
            NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_NOSIZE);
    }

    /// <inheritdoc/>
    protected override void Relayout() => Redraw();

    // GetDpiForWindow is valid only after the handle is created.
    private double GetDpiScale()
    {
        EnsureHandleCreated();
        uint dpi = NativeMethods.GetDpiForWindow(Handle);
        if (dpi == 0)
        {
            dpi = 96;
        }
        return dpi / 96.0;
    }

    // Top left = cursor + offset × dpiScale (no centering by half the indicator size).
    private Point ComputeScreenPosition(Point cursor, double dpiScale)
    {
        int x = cursor.X + (int)Math.Round(_settings.OffsetX * dpiScale);
        int y = cursor.Y + (int)Math.Round(_settings.OffsetY * dpiScale);
        return new Point(x, y);
    }

    private void Redraw()
    {
        EnsureHandleCreated();
        double dpiScale = GetDpiScale();

        // Clamped defensively just before drawing.
        double clampedSize = Math.Clamp(_settings.Size, 20.0, 100.0);
        int physicalSize = Math.Max(1, (int)Math.Round(clampedSize * dpiScale));

        Bitmap? bitmap = _bitmap;
        if (bitmap is null || bitmap.Width != physicalSize || bitmap.Height != physicalSize)
        {
            bitmap?.Dispose();
            // UpdateLayeredWindow(AC_SRC_ALPHA) requires premultiplied alpha.
            bitmap = new Bitmap(physicalSize, physicalSize, PixelFormat.Format32bppPArgb);
        }
        _bitmap = bitmap;

        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var brush = new SolidBrush(_color);
            g.FillEllipse(brush, 0, 0, physicalSize, physicalSize);

            using var font = new Font(FontFamilyName, physicalSize * FontSizeRatioToWindow, FontStyle.Bold, GraphicsUnit.Pixel);
            using var textBrush = new SolidBrush(Color.White);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            };
            g.DrawString(_imeOnText, font, textBrush, new RectangleF(0, 0, physicalSize, physicalSize), format);
        }

        double clampedOpacity = Math.Clamp(_settings.Opacity, 0.1, 1.0);
        byte alpha = (byte)Math.Clamp((int)Math.Round(clampedOpacity * 255.0), 0, 255);

        // Read on the first draw rather than at construction.
        _lastCursorPosition ??= Cursor.Position;
        Point position = ComputeScreenPosition(_lastCursorPosition.Value, dpiScale);
        Present(bitmap, position, alpha);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bitmap?.Dispose();
            _bitmap = null;
        }
        base.Dispose(disposing);
    }
}
