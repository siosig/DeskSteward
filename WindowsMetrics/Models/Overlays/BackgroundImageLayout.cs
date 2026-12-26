namespace WindowsMetrics.Models.Overlays;

public static class BackgroundImageLayout
{
    public const int DefaultLogicalSize = 128;

    public const int DefaultLogicalMargin = 16;

    // Reference DPI for logical px (100%).
    private const int BaseDpi = 96;

    public static Rectangle Compute(
        Rectangle workArea,
        uint dpi,
        int logicalSize = DefaultLogicalSize,
        int logicalMargin = DefaultLogicalMargin)
    {
        // A 0 from a GetDpiForMonitor failure, etc. is treated as 100%.
        int effectiveDpi = dpi == 0 ? BaseDpi : (int)dpi;

        // MulDiv multiplies using a 64-bit intermediate value, then divides and rounds to the nearest integer (not truncation).
        // https://learn.microsoft.com/windows/win32/api/winbase/nf-winbase-muldiv
        int size = MulDiv(logicalSize, effectiveDpi, BaseDpi);
        int margin = MulDiv(logicalMargin, effectiveDpi, BaseDpi);

        // Fit within the shorter side of the work area minus the margins on both sides (shrink on a very small work area; minimum 1 px).
        int avail = Math.Min(workArea.Width, workArea.Height) - 2 * margin;
        if (size > avail)
        {
            size = Math.Max(1, avail);
        }

        // Anchored at the top right: inward from the right edge and down from the top edge by the margin.
        int left = workArea.Right - margin - size;
        int top = workArea.Top + margin;
        return new Rectangle(left, top, size, size);
    }

    // Reproduces the arithmetic of the Win32 API MulDiv (the implementation is duplicated because this function must make no Win32 calls).
    // Multiply using a 64-bit intermediate value, add ± denominator/2 according to the sign of the product, then do integer division
    // (C# integer division truncates toward 0, so combined with this it becomes "rounding to the nearest integer").
    // The actual arguments of this function are always non-negative (logicalSize/logicalMargin are non-negative, effectiveDpi and BaseDpi are positive),
    // but, following general MulDiv implementations (Wine, etc.), it rounds correctly for signed values too.
    // https://learn.microsoft.com/windows/win32/api/winbase/nf-winbase-muldiv
    internal static int MulDiv(int number, int numerator, int denominator)
    {
        long product = (long)number * numerator;
        int half = denominator / 2;
        long adjusted = product >= 0 ? product + half : product - half;
        return (int)(adjusted / denominator);
    }
}
