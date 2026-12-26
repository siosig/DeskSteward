using WindowsMetrics.Models.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins;

public sealed class DesktopPinRuleTests
{
    [Theory]
    [InlineData("notepad", "notepad")]
    [InlineData("  Notepad.EXE  ", "Notepad")]
    [InlineData(".exe", "")]
    public void NormalizedProcessName_StripsExeAndTrims(string input, string expected) => Assert.Equal(expected, new DesktopPinRule { ProcessName = input }.NormalizedProcessName());

    [Fact]
    public void Clone_CopiesValues()
    {
        DesktopPinRule copy = new DesktopPinRule { ProcessName = "a", IsEnabled = false }.Clone();

        Assert.Equal("a", copy.ProcessName);
        Assert.False(copy.IsEnabled);
    }

    [Theory]
    [InlineData("notepad", DesktopPinRuleError.None)]
    [InlineData("", DesktopPinRuleError.EmptyName)]
    [InlineData("   ", DesktopPinRuleError.EmptyName)]
    [InlineData(".exe", DesktopPinRuleError.EmptyName)]
    [InlineData("applicationframehost.exe", DesktopPinRuleError.UnsupportedHost)]
    [InlineData("A", DesktopPinRuleError.DuplicateName)]
    public void Validate_ReturnsExpected(string input, DesktopPinRuleError expected) => Assert.Equal(expected, DesktopPinRuleValidator.Validate(input, ["a.exe"]));

    [Fact]
    public void Validate_HostIsReportedBeforeDuplicate()
    {
        Assert.Equal(
            DesktopPinRuleError.UnsupportedHost,
            DesktopPinRuleValidator.Validate("ApplicationFrameHost", ["ApplicationFrameHost"]));
    }
}
