namespace WindowsMetrics.Models.Ime;

public static class IndicatorPixelAnalyzer
{
    // Constants based on measurements. Under Japanese input, the "A" glyph is 7.1% and the hiragana "a" glyph is 11.3%, so the ratio threshold is 8.5%.
    private const int BorderSize = 5;
    private const int TopMargin = 3;
    private const int BottomMargin = 8;
    private const int DiffThreshold = 30;
    private const double TextRatioThreshold = 0.085;

    public static bool HasText(ReadOnlySpan<byte> bgra, int width, int height, int stride)
    {
        long bgBrightnessSum = 0;
        int bgPixelCount = 0;

        // The background is sampled from the left edge, right edge and bottom edge. The top row is excluded.
        for (int y = 1; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool isBorder = x < BorderSize || x >= width - BorderSize || y >= height - BorderSize;
                if (!isBorder)
                {
                    continue;
                }

                bgBrightnessSum += Brightness(bgra, (y * stride) + (x * 4));
                bgPixelCount++;
            }
        }

        if (bgPixelCount == 0)
        {
            return false;
        }

        int bgBrightness = (int)(bgBrightnessSum / bgPixelCount);

        int textPixels = 0;
        int innerPixels = 0;
        for (int y = TopMargin; y < height - BottomMargin; y++)
        {
            for (int x = BorderSize; x < width - BorderSize; x++)
            {
                innerPixels++;
                if (Math.Abs(Brightness(bgra, (y * stride) + (x * 4)) - bgBrightness) > DiffThreshold)
                {
                    textPixels++;
                }
            }
        }

        if (innerPixels == 0)
        {
            return false;
        }

        double textRatio = (double)textPixels / innerPixels;
        return textRatio > TextRatioThreshold;
    }

    private static int Brightness(ReadOnlySpan<byte> bgra, int offset) =>
        ((bgra[offset + 2] * 299) + (bgra[offset + 1] * 587) + (bgra[offset] * 114)) / 1000;
}
