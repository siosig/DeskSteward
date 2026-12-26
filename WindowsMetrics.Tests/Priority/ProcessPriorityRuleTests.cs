using WindowsMetrics.Models.Priority;

namespace WindowsMetrics.Tests.Priority;

public sealed class ProcessPriorityRuleTests
{
    [Fact]
    public void NormalizedNameStripsExeAndTrim()
    {
        var r = new ProcessPriorityRule
        {
            ProcessName = "  chrome.exe "
        };
        Assert.Equal("chrome", r.NormalizedProcessName());

        r.ProcessName = "NOTEPAD.EXE";
        Assert.Equal("NOTEPAD", r.NormalizedProcessName());

        r.ProcessName = "foo";
        Assert.Equal("foo", r.NormalizedProcessName());
    }

    [Fact]
    public void IsValidRejectsBlankNames()
    {
        var r = new ProcessPriorityRule
        {
            ProcessName = ""
        };
        Assert.False(r.IsValid());

        r.ProcessName = "   ";
        Assert.False(r.IsValid());

        r.ProcessName = "x";
        Assert.True(r.IsValid());
    }

    [Fact]
    public void ValidatedMaxBackoffExponentClamps()
    {
        var r = new ProcessPriorityRule
        {
            MaxBackoffExponent = -5
        };
        Assert.Equal(0, r.ValidatedMaxBackoffExponent());

        r.MaxBackoffExponent = 99;
        Assert.Equal(10, r.ValidatedMaxBackoffExponent());

        r.MaxBackoffExponent = 5;
        Assert.Equal(5, r.ValidatedMaxBackoffExponent());
    }

    // Verifies the defaults as they are (a mixed-up initializer changes the behavior when an item is missing
    // from the settings, so it is tested explicitly).
    [Fact]
    public void DefaultValuesMatchSpec()
    {
        var r = new ProcessPriorityRule();

        Assert.Equal(string.Empty, r.ProcessName);
        Assert.Equal(PriorityLevel.Normal, r.TargetPriority);
        Assert.Equal(6, r.MaxBackoffExponent);
        Assert.True(r.IsEnabled);
        Assert.False(r.UseECoreOnly);
    }

    [Fact]
    public void CloneCopiesValuesIntoNewInstance()
    {
        var r = new ProcessPriorityRule
        {
            ProcessName = "chrome",
            TargetPriority = PriorityLevel.Idle,
            MaxBackoffExponent = 3,
            IsEnabled = false,
            UseECoreOnly = true,
        };

        ProcessPriorityRule copy = r.Clone();

        Assert.NotSame(r, copy);
        Assert.Equivalent(r, copy, strict: true);
    }
}
