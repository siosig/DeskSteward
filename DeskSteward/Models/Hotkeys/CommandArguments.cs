using System.Diagnostics;
using System.Globalization;

namespace DeskSteward.Models.Hotkeys;

/// <summary>Derives the values used for execution from an internal command's ID and argument.</summary>
public static class CommandArguments
{
    /// <summary>Virtual desktop move direction (left).</summary>
    public const uint DirectionLeft = 3;

    /// <summary>Virtual desktop move direction (right).</summary>
    public const uint DirectionRight = 4;

    // Lower limit for the operation that reduces opacity. Going below it makes the window impossible to find.
    private const byte MinSteppedAlpha = 25;

    /// <summary>Returns the priority class for command IDs 46-49.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An ID other than 46-49.</exception>
    public static ProcessPriorityClass PriorityClassFor(int commandId) => commandId switch
    {
        46 => ProcessPriorityClass.Idle,
        47 => ProcessPriorityClass.Normal,
        48 => ProcessPriorityClass.High,
        49 => ProcessPriorityClass.RealTime,
        _ => throw new ArgumentOutOfRangeException(nameof(commandId)),
    };

    /// <summary>Returns the move direction for command IDs 236-239 and whether to switch after moving.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An ID other than 236-239.</exception>
    public static (uint Direction, bool Follow) WindowMoveFor(int commandId) => commandId switch
    {
        236 => (DirectionRight, false),
        237 => (DirectionLeft, false),
        238 => (DirectionRight, true),
        239 => (DirectionLeft, true),
        _ => throw new ArgumentOutOfRangeException(nameof(commandId)),
    };

    /// <summary>Adds the increment to the current alpha. When lowering, stops at the lower limit (or at the current value if it is already below the limit).</summary>
    public static byte NextAlpha(byte current, int delta)
    {
        int min = Math.Min(current, MinSteppedAlpha);
        return (byte)Math.Clamp(current + delta, min, 255);
    }

    /// <summary>Reads the leading signed integer and ignores the rest. False if there are no digits or the value exceeds int.</summary>
    public static bool TryReadLeadingInt(ReadOnlySpan<char> text, out int value)
    {
        int i = 0;
        if (i < text.Length && text[i] is '+' or '-')
        {
            i++;
        }

        int digitsStart = i;
        while (i < text.Length && char.IsAsciiDigit(text[i]))
        {
            i++;
        }

        if (i == digitsStart)
        {
            value = 0;
            return false;
        }

        return int.TryParse(text[..i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Returns whether the OS supports virtual desktop operations (build 22000 or later).</summary>
    // Windows 10 and 11 are both Major=10, Minor=0; only the build number differs.
    public static bool IsWindows11OrLater(Version osVersion)
    {
        ArgumentNullException.ThrowIfNull(osVersion);
        return osVersion.Major >= 10 && osVersion.Build >= 22000;
    }
}
