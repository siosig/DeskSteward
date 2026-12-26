using System.Runtime.InteropServices;
using System.Windows.Automation;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Ime;
using DeskSteward.Services.Abstractions.Ime;

namespace DeskSteward.Infrastructure.Ime;

/// <summary>Determines IME ON/OFF from the pixels of the taskbar input indicator (hiragana "a" / "A").</summary>
public sealed class PixelImeDetector(TimeProvider timeProvider) : IPixelImeDetector
{
    // UI Automation search is expensive, so only the rectangle is reused for this interval.
    private static readonly TimeSpan IndicatorSearchInterval = TimeSpan.FromSeconds(60);

    private readonly Lock _lock = new();

    // The caches and GDI resources below are read and written only inside _lock.
    private RECT _cachedRect;
    private bool _hasCachedRect;
    private TimeSpan _lastIndicatorSearch;

    private nint _screenDc;
    private nint _memDc;
    private nint _bitmap;
    private nint _oldBitmap;
    private int _gdiWidth;
    private int _gdiHeight;
    private byte[] _pixelBuffer = [];

    /// <summary>Rereads the pixels on every call. Returns null if the language is not Japanese or cannot be determined.</summary>
    public bool? DetectImeStateTimed(LanguageType language)
    {
        using var _ = DpiAwarenessScope.EnterPerMonitorV2();

        if (language != LanguageType.Japanese)
        {
            return null;
        }

        lock (_lock)
        {
            RECT rect = FindIndicatorRectLocked();
            if (RectIsEmpty(rect) || rect.Width < 5 || rect.Height < 5)
            {
                return null;
            }

            return AnalyzeIndicatorWithBitBltLocked(rect);
        }
    }

    /// <summary>Discards the cached rectangle.</summary>
    public void ClearCache()
    {
        lock (_lock)
        {
            _hasCachedRect = false;
            _cachedRect = default;
            _lastIndicatorSearch = default;
        }
    }

    public void ReleaseResources()
    {
        lock (_lock)
        {
            ReleaseGdiResourcesLocked();
        }
    }

    private static bool RectIsEmpty(RECT rc) => rc.Width <= 0 || rc.Height <= 0;

    private RECT FindIndicatorRectLocked()
    {
        TimeSpan now = MonotonicNow();
        if (_hasCachedRect && (now - _lastIndicatorSearch) < IndicatorSearchInterval)
        {
            return _cachedRect;
        }

        RECT foundRect = FindInputIndicatorByUia();
        _lastIndicatorSearch = now;
        _cachedRect = foundRect;
        _hasCachedRect = !RectIsEmpty(foundRect);
        return foundRect;
    }

    // Use a monotonic time unaffected by clock adjustments and daylight saving time.
    private TimeSpan MonotonicNow() => timeProvider.GetElapsedTime(0, timeProvider.GetTimestamp());

    private static RECT FindInputIndicatorByUia()
    {
        nint tray = NativeMethods.FindWindowW("Shell_TrayWnd", null);
        if (tray == 0)
        {
            return default;
        }

        var trayElement = AutomationElement.FromHandle(tray);
        if (trayElement is null)
        {
            return default;
        }

        Condition condition = new OrCondition(
            new PropertyCondition(AutomationElement.NameProperty, "入力インジケーター"),
            new PropertyCondition(AutomationElement.NameProperty, "Input indicator"));

        AutomationElement? indicator = trayElement.FindFirst(TreeScope.Descendants, condition);
        if (indicator is null)
        {
            return default;
        }

        System.Windows.Rect bounds = indicator.Current.BoundingRectangle;
        if (bounds.IsEmpty)
        {
            return default;
        }

        return new RECT
        {
            Left = (int)Math.Round(bounds.Left),
            Top = (int)Math.Round(bounds.Top),
            Right = (int)Math.Round(bounds.Right),
            Bottom = (int)Math.Round(bounds.Bottom),
        };
    }

    // Reuse the allocated resources while the width and height are unchanged.
    private bool EnsureGdiResourcesLocked(int width, int height)
    {
        if (_screenDc != 0 && _memDc != 0 && _bitmap != 0 && _gdiWidth == width && _gdiHeight == height)
        {
            return true;
        }

        ReleaseGdiResourcesLocked();

        _screenDc = NativeMethods.GetDC(0);
        if (_screenDc == 0)
        {
            return false;
        }

        _memDc = NativeMethods.CreateCompatibleDC(_screenDc);
        if (_memDc == 0)
        {
            ReleaseGdiResourcesLocked();
            return false;
        }

        _bitmap = NativeMethods.CreateCompatibleBitmap(_screenDc, width, height);
        if (_bitmap == 0)
        {
            ReleaseGdiResourcesLocked();
            return false;
        }

        _oldBitmap = NativeMethods.SelectObject(_memDc, _bitmap);
        _gdiWidth = width;
        _gdiHeight = height;
        _pixelBuffer = new byte[width * height * 4];
        return true;
    }

    private void ReleaseGdiResourcesLocked()
    {
        if (_memDc != 0 && _oldBitmap != 0)
        {
            NativeMethods.SelectObject(_memDc, _oldBitmap);
            _oldBitmap = 0;
        }

        if (_bitmap != 0)
        {
            NativeMethods.DeleteObject(_bitmap);
            _bitmap = 0;
        }

        if (_memDc != 0)
        {
            NativeMethods.DeleteDC(_memDc);
            _memDc = 0;
        }

        if (_screenDc != 0)
        {
            _ = NativeMethods.ReleaseDC(0, _screenDc);
            _screenDc = 0;
        }

        _gdiWidth = 0;
        _gdiHeight = 0;
        _pixelBuffer = [];
    }

    private bool AnalyzeIndicatorWithBitBltLocked(RECT rect)
    {
        int left = rect.Left;
        int top = rect.Top;
        int width = rect.Width;
        int height = rect.Height;

        if (!EnsureGdiResourcesLocked(width, height))
        {
            return false;
        }

        if (!NativeMethods.BitBlt(_memDc, 0, 0, width, height, _screenDc, left, top, NativeConstants.SRCCOPY))
        {
            return false;
        }

        // GetDIBits requires that the bitmap not be selected into a DC.
        NativeMethods.SelectObject(_memDc, _oldBitmap);

        BITMAPINFOHEADER bmi = default;
        bmi.BiSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
        bmi.BiWidth = width;
        bmi.BiHeight = height;
        bmi.BiPlanes = 1;
        bmi.BiBitCount = 32;
        bmi.BiCompression = 0; // BI_RGB

        int stride = width * 4;
        int scanLinesCopied = NativeMethods.GetDIBits(
            _screenDc, _bitmap, 0, (uint)height, _pixelBuffer, ref bmi, 0 /* DIB_RGB_COLORS */);

        _oldBitmap = NativeMethods.SelectObject(_memDc, _bitmap);

        if (scanLinesCopied == 0)
        {
            return false;
        }

        return IndicatorPixelAnalyzer.HasText(_pixelBuffer, width, height, stride);
    }
}
