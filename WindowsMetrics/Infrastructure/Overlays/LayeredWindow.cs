using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;

namespace WindowsMetrics.Infrastructure.Overlays;

using Color = System.Drawing.Color;
using Point = System.Drawing.Point;

/// <summary>
/// Base class of click-through layered windows that transfer an ARGB <see cref="Bitmap"/> drawn with GDI+ by
/// <c>UpdateLayeredWindow</c>. It derives from <see cref="NativeWindow"/> because <c>WS_EX_LAYERED</c> does not go
/// well with the WinForms <c>WM_PAINT</c> pipeline.
/// </summary>
public abstract class LayeredWindow : NativeWindow, IDisposable
{
    private bool _disposed;

    /// <summary>
    /// When true, every Z-order change request received by <c>WM_WINDOWPOSCHANGING</c> is rewritten to
    /// <c>HWND_BOTTOM</c>.
    /// </summary>
    protected virtual bool BottomMost => false;

    /// <summary>
    /// The intent last set by <see cref="Show"/> / <see cref="Hide"/>, not the actual visibility on the OS. A window
    /// hidden on purpose is not restored on <c>WM_SIZE(SIZE_MINIMIZED)</c>.
    /// </summary>
    public bool IsShown { get; private set; }

    /// <summary>
    /// Creates the window handle if there is none. The 1x1 size is a placeholder replaced by the first
    /// <see cref="Present"/>.
    /// </summary>
    protected void EnsureHandleCreated()
    {
        if (Handle != 0)
        {
            return;
        }

        var cp = new CreateParams
        {
            ClassName = null,
            Caption = null,
            Style = NativeConstants.WS_POPUP,
            ExStyle = NativeConstants.WS_EX_LAYERED | NativeConstants.WS_EX_TRANSPARENT
                      | NativeConstants.WS_EX_TOOLWINDOW | NativeConstants.WS_EX_NOACTIVATE,
            X = 0,
            Y = 0,
            Width = 1,
            Height = 1,
            Parent = 0,
        };
        CreateHandle(cp);
    }

    /// <summary>
    /// Transfers <paramref name="bitmap"/> to this window with <c>UpdateLayeredWindow(ULW_ALPHA)</c>. Draw it with
    /// <see cref="PixelFormat.Format32bppPArgb"/>; straight alpha darkens the edges.
    /// </summary>
    /// <param name="bitmap">Bitmap to transfer. Its physical pixel size becomes the window size.</param>
    /// <param name="screenPosition">Top-left destination in physical virtual-screen coordinates.</param>
    /// <param name="alpha">Opacity of the whole window (0 to 255).</param>
    protected void Present(Bitmap bitmap, Point screenPosition, byte alpha)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        EnsureHandleCreated();

        Graphics? screenGraphics = null;
        nint hdcScreen = 0;
        nint hdcMem = 0;
        nint hBitmap = 0;
        nint oldBitmap = 0;
        try
        {
            screenGraphics = Graphics.FromHwnd(0);
            hdcScreen = screenGraphics.GetHdc();

            hdcMem = NativeMethods.CreateCompatibleDC(hdcScreen);
            if (hdcMem == 0)
            {
                return;
            }

            hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
            oldBitmap = NativeMethods.SelectObject(hdcMem, hBitmap);

            var pptDst = new POINT { X = screenPosition.X, Y = screenPosition.Y };
            var pptSrc = new POINT { X = 0, Y = 0 };
            var size = new SIZE { CX = bitmap.Width, CY = bitmap.Height };
            var blend = new BLENDFUNCTION
            {
                BlendOp = NativeConstants.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = alpha,
                AlphaFormat = NativeConstants.AC_SRC_ALPHA,
            };

            NativeMethods.UpdateLayeredWindow(
                Handle, hdcScreen, ref pptDst, ref size,
                hdcMem, ref pptSrc, 0, ref blend, NativeConstants.ULW_ALPHA);
        }
        finally
        {
            if (hdcMem != 0)
            {
                if (oldBitmap != 0)
                {
                    NativeMethods.SelectObject(hdcMem, oldBitmap);
                }
                NativeMethods.DeleteDC(hdcMem);
            }
            if (hBitmap != 0)
            {
                NativeMethods.DeleteObject(hBitmap);
            }
            if (screenGraphics is not null)
            {
                if (hdcScreen != 0)
                {
                    screenGraphics.ReleaseHdc(hdcScreen);
                }
                screenGraphics.Dispose();
            }
        }
    }

    /// <summary>Shows the window without activating it. Does nothing if already shown.</summary>
    public virtual void Show()
    {
        if (IsShown)
        {
            return;
        }
        EnsureHandleCreated();
        IsShown = true;
        NativeMethods.ShowWindow(Handle, NativeConstants.SW_SHOWNOACTIVATE);
    }

    /// <summary>Hides the window. Does nothing if already hidden.</summary>
    public virtual void Hide()
    {
        if (!IsShown)
        {
            return;
        }
        IsShown = false;
        if (Handle != 0)
        {
            NativeMethods.ShowWindow(Handle, NativeConstants.SW_HIDE);
        }
    }

    /// <summary>Recomputes content and position after a change in DPI, displays or work area.</summary>
    protected abstract void Relayout();

    /// <inheritdoc/>
    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case NativeConstants.WM_WINDOWPOSCHANGING:
                if (BottomMost)
                {
                    ForceBottomMost(ref m);
                }
                return;

            case NativeConstants.WM_SIZE:
                // Self-restore when minimized by the shell with Win+D etc. Not done when hidden on purpose.
                if ((int)m.WParam == NativeConstants.SIZE_MINIMIZED && IsShown)
                {
                    NativeMethods.ShowWindow(Handle, NativeConstants.SW_SHOWNOACTIVATE);
                }
                return;

            case NativeConstants.WM_DPICHANGED:
            case NativeConstants.WM_DISPLAYCHANGE:
                Relayout();
                return;

            case NativeConstants.WM_SETTINGCHANGE:
                if ((int)m.WParam == NativeConstants.SPI_SETWORKAREA)
                {
                    Relayout();
                }
                return;
        }

        base.WndProc(ref m);
    }

    // Forces Z-order change requests to the bottom unless the caller keeps the Z order (SWP_NOZORDER).
    // https://learn.microsoft.com/windows/win32/winmsg/wm-windowposchanging
    private static void ForceBottomMost(ref Message m)
    {
        WINDOWPOS pos = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
        if ((pos.Flags & NativeConstants.SWP_NOZORDER) != 0)
        {
            return;
        }
        pos.HwndInsertAfter = NativeConstants.HWND_BOTTOM;
        Marshal.StructureToPtr(pos, m.LParam, false);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Destroys the window handle. Derived classes call this after releasing their GDI+ resources.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }
        if (disposing && Handle != 0)
        {
            DestroyHandle();
        }
        _disposed = true;
    }
}
