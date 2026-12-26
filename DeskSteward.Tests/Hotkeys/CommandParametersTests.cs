using System.Diagnostics;
using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Tests.Hotkeys;

/// <summary>Tests for values derived from internal command IDs and arguments.</summary>
public sealed class CommandParametersTests
{
    [Theory]
    [InlineData(46, ProcessPriorityClass.Idle)]
    [InlineData(47, ProcessPriorityClass.Normal)]
    [InlineData(48, ProcessPriorityClass.High)]
    [InlineData(49, ProcessPriorityClass.RealTime)]
    public void PriorityClassFor_MatchesDisplayName(int id, ProcessPriorityClass expected) => Assert.Equal(expected, CommandArguments.PriorityClassFor(id));

    [Theory]
    [InlineData(236, 4u, false)]
    [InlineData(237, 3u, false)]
    [InlineData(238, 4u, true)]
    [InlineData(239, 3u, true)]
    public void WindowMoveFor_ReturnsDirectionAndFollow(int id, uint direction, bool follow) => Assert.Equal((direction, follow), CommandArguments.WindowMoveFor(id));

    [Theory]
    [InlineData(200, 10, 210)]
    [InlineData(200, -10, 190)]
    [InlineData(255, -10, 245)]
    [InlineData(250, 10, 255)]
    [InlineData(255, 10, 255)]
    [InlineData(30, -10, 25)]   // Lower bound. Never fully transparent
    [InlineData(25, -10, 25)]
    [InlineData(10, -10, 10)]   // Lowering from a state more transparent than the lower bound must not make it more opaque
    [InlineData(10, 10, 20)]
    public void NextAlpha_StepsFromCurrentValue(byte current, int delta, byte expected) => Assert.Equal(expected, CommandArguments.NextAlpha(current, delta));

    [Theory]
    [InlineData("5", 5)]
    [InlineData("+5", 5)]
    [InlineData("-3", -3)]
    [InlineData("50", 50)]
    [InlineData("0", 0)]
    [InlineData("100", 100)]
    [InlineData("2147483647", int.MaxValue)] // Exactly int.MaxValue
    public void TryReadLeadingInt_ParsesValidLeadingInteger(string input, int expected)
    {
        bool ok = CommandArguments.TryReadLeadingInt(input, out int value);

        Assert.True(ok);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("50abc", 50)]   // Trailing non-digits are ignored
    [InlineData("+50abc", 50)]
    [InlineData("-3xyz", -3)]
    [InlineData("5.5", 5)]      // The decimal point is not a digit, so parsing stops at "5"
    public void TryReadLeadingInt_IgnoresTrailingNonDigits(string input, int expected)
    {
        bool ok = CommandArguments.TryReadLeadingInt(input, out int value);

        Assert.True(ok);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("+")]
    [InlineData("-")]
    [InlineData("V50")]         // Starts with neither a sign nor a digit
    [InlineData("99999999999")] // Exceeds the int range
    [InlineData("-99999999999")]
    public void TryReadLeadingInt_FailsForInvalidInput(string input)
    {
        bool ok = CommandArguments.TryReadLeadingInt(input, out int value);

        Assert.False(ok);
        Assert.Equal(0, value);
    }

    [Theory]
    [InlineData(10, 0, 22000)]  // Windows 11 21H2 minimum build (exactly the boundary value)
    [InlineData(10, 0, 22621)]  // Windows 11 22H2
    [InlineData(10, 0, 26100)]  // Windows 11 24H2
    [InlineData(11, 0, 22000)]  // true if the build meets the condition, even if the major version rises to 11 in the future
    public void ReturnsTrueForWindows11OrLaterBuilds(int major, int minor, int build)
    {
        var version = new Version(major, minor, build, 0);
        Assert.True(CommandArguments.IsWindows11OrLater(version));
    }

    [Theory]
    [InlineData(10, 0, 19045)]  // Windows 10 22H2 (older than Windows 11)
    [InlineData(10, 0, 19044)]
    [InlineData(6, 3, 9600)]    // Windows 8.1
    [InlineData(10, 0, 21999)]  // One below the boundary value
    public void ReturnsFalseForOlderThanWindows11Builds(int major, int minor, int build)
    {
        var version = new Version(major, minor, build, 0);
        Assert.False(CommandArguments.IsWindows11OrLater(version));
    }

    [Fact]
    public void BoundaryBuildNumberIsInclusive()
    {
        Assert.True(CommandArguments.IsWindows11OrLater(new Version(10, 0, 22000, 0)));
        Assert.False(CommandArguments.IsWindows11OrLater(new Version(10, 0, 21999, 0)));
    }

    [Fact]
    public void MajorVersionBelow10IsNeverWindows11OrLater() =>
        // false if the major version is below 10, even when only the build number is large
        // (confirms that the major side of the AND condition works independently; a combination that does not exist).
        Assert.False(CommandArguments.IsWindows11OrLater(new Version(9, 0, 99999, 0)));

    [Fact]
    public void HighMajorVersionAloneIsNotSufficientWithoutBuildNumber() =>
        // false if the build is below 22000, even when the major version is 10 or higher
        // (confirms that this is not an "OR" check that becomes true unconditionally when the major version rises,
        // but the same "AND of each field independently" check as VerifyVersionInfoW;
        // a combination that does not exist).
        Assert.False(CommandArguments.IsWindows11OrLater(new Version(11, 0, 21999, 0)));
}
