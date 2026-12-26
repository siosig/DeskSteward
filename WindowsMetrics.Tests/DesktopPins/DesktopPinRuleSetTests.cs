using WindowsMetrics.Models.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins;

public sealed class DesktopPinRuleSetTests
{
    private static DesktopPinRule Rule(string name, bool enabled = true) => new() { ProcessName = name, IsEnabled = enabled };

    [Fact]
    public void IsEnabled_IgnoresCaseAndExe()
    {
        var set = DesktopPinRuleSet.Create([Rule(" Notepad.EXE ")]);

        Assert.True(set.HasEnabledRules);
        Assert.True(set.IsEnabled("notepad"));
        Assert.False(set.IsEnabled("calc"));
    }

    [Fact]
    public void Create_ExcludesDisabledEmptyAndUwpHost()
    {
        var set = DesktopPinRuleSet.Create(
            [Rule("a", enabled: false), Rule(""), Rule(".exe"), Rule("ApplicationFrameHost.exe")]);

        Assert.False(set.HasEnabledRules);
        Assert.False(set.IsEnabled("a"));
        Assert.False(set.IsEnabled("ApplicationFrameHost"));
    }

    [Fact]
    public void Create_DuplicateIsEnabledIfAnyRuleIsEnabled()
    {
        var set = DesktopPinRuleSet.Create([Rule("a", enabled: false), Rule("A.exe")]);

        Assert.True(set.IsEnabled("a"));
    }

    [Fact]
    public void Empty_HasNoRules() => Assert.False(DesktopPinRuleSet.Empty.HasEnabledRules);
}
