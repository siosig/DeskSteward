namespace WindowsMetrics.Models.Features;

// Only these characters count as whitespace. string.Trim() covers more (U+00A0 and others) and would
// change how saved settings are read.
internal static class CppTrim
{
    public static bool IsWhitespace(char c) =>
        c is ' ' or '\t' or '\n' or '\r' or '\v' or '\f' or '　';

    public static string Trim(string src)
    {
        int begin = 0;
        int end = src.Length;
        while (begin < end && IsWhitespace(src[begin]))
        {
            begin++;
        }
        while (begin < end && IsWhitespace(src[end - 1]))
        {
            end--;
        }
        return src[begin..end];
    }

    /// <summary>Removes a trailing ".exe" (case-insensitive) and whitespace at both ends.</summary>
    public static string StripExeAndTrim(string name)
    {
        string trimmed = Trim(name);
        const string exeSuffix = ".exe";
        if (trimmed.EndsWith(exeSuffix, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^exeSuffix.Length];
            int end = trimmed.Length;
            while (end > 0 && IsWhitespace(trimmed[end - 1]))
            {
                end--;
            }
            trimmed = trimmed[..end];
        }
        return trimmed;
    }
}
