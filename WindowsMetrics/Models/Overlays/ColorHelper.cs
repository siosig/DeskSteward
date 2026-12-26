namespace WindowsMetrics.Models.Overlays;

using Color = System.Drawing.Color;

public static class ColorHelper
{
    // Fallback color for empty or invalid input (gray: R=G=B=128, A=255).
    private static readonly Color GrayFallback = Color.FromArgb(255, 128, 128, 128);

    public static Color ParseColor(string? hex)
    {
        ReadOnlySpan<char> h = TrimAndStripHash(hex);
        if (h.IsEmpty)
        {
            return GrayFallback;
        }

        byte a = 255, r = 0, g = 0, b = 0;
        bool ok = h.Length switch
        {
            // #RGB
            3 => TryParseSingleHexNibble(h[0], out r) &&
                                 TryParseSingleHexNibble(h[1], out g) &&
                                 TryParseSingleHexNibble(h[2], out b),
            // #RGBA (alpha is last)
            4 => TryParseSingleHexNibble(h[0], out r) &&
                                 TryParseSingleHexNibble(h[1], out g) &&
                                 TryParseSingleHexNibble(h[2], out b) &&
                                 TryParseSingleHexNibble(h[3], out a),
            // #RRGGBB
            6 => TryParseHexByte(h[..2], out r) &&
                                 TryParseHexByte(h.Slice(2, 2), out g) &&
                                 TryParseHexByte(h.Slice(4, 2), out b),
            // #AARRGGBB
            8 => TryParseHexByte(h[..2], out a) &&
                                 TryParseHexByte(h.Slice(2, 2), out r) &&
                                 TryParseHexByte(h.Slice(4, 2), out g) &&
                                 TryParseHexByte(h.Slice(6, 2), out b),
            _ => false,
        };
        return ok ? Color.FromArgb(a, r, g, b) : GrayFallback;
    }

    public static string ToArgbHex(Color color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    public static string ToRgbHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static bool IsValidHexColor(string? hex)
    {
        ReadOnlySpan<char> h = TrimAndStripHash(hex);
        if (h.IsEmpty)
        {
            return false;
        }
        if (h.Length is not (3 or 4 or 6 or 8))
        {
            return false;
        }

        foreach (char c in h)
        {
            if (!IsAsciiHexDigit(c))
            {
                return false;
            }
        }
        return true;
    }

    // Trim surrounding whitespace and remove a leading '#'.
    private static ReadOnlySpan<char> TrimAndStripHash(string? s)
    {
        ReadOnlySpan<char> span = s is null ? [] : s.AsSpan().Trim();
        if (!span.IsEmpty && span[0] == '#')
        {
            span = span[1..];
        }
        return span;
    }

    private static bool IsAsciiHexDigit(char c) =>
c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    // Convert a 1-digit hex to a byte (expands 0xF to 0xFF).
    private static bool TryParseSingleHexNibble(char c, out byte result)
    {
        if (!TryHexDigitValue(c, out int v))
        {
            result = 0;
            return false;
        }
        result = (byte)((v << 4) | v);
        return true;
    }

    // Convert a 2-digit hex to a byte.
    private static bool TryParseHexByte(ReadOnlySpan<char> two, out byte result)
    {
        result = 0;
        if (two.Length != 2 || !TryHexDigitValue(two[0], out int hi) || !TryHexDigitValue(two[1], out int lo))
        {
            return false;
        }
        result = (byte)((hi << 4) | lo);
        return true;
    }

    private static bool TryHexDigitValue(char c, out int value)
    {
        if (c is >= '0' and <= '9') { value = c - '0'; return true; }
        if (c is >= 'a' and <= 'f') { value = c - 'a' + 10; return true; }
        if (c is >= 'A' and <= 'F') { value = c - 'A' + 10; return true; }
        value = 0;
        return false;
    }
}
