using Serilog.Events;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Tests.Diagnostics;

public sealed class FeatureLogTests
{
    [Theory]
    [InlineData(LogLevel.Trace, LogEventLevel.Verbose)]
    [InlineData(LogLevel.Debug, LogEventLevel.Debug)]
    [InlineData(LogLevel.Info, LogEventLevel.Information)]
    [InlineData(LogLevel.Warn, LogEventLevel.Warning)]
    [InlineData(LogLevel.Error, LogEventLevel.Error)]
    [InlineData(LogLevel.Critical, LogEventLevel.Fatal)]
    public void ToSerilogLevel_MapsEveryLevel(LogLevel level, LogEventLevel expected) =>
        Assert.Equal(expected, FeatureLog.ToSerilogLevel(level));

    [Fact]
    public void SetLevel_SwitchesTheRunningLevel()
    {
        var original = FeatureLog.LevelSwitch.MinimumLevel;
        try
        {
            FeatureLog.SetLevel(LogLevel.Debug);
            Assert.Equal(LogEventLevel.Debug, FeatureLog.LevelSwitch.MinimumLevel);
        }
        finally
        {
            FeatureLog.LevelSwitch.MinimumLevel = original;
        }
    }

    [Fact]
    public void LevelSwitch_StartsAtWarning() =>
        Assert.Equal(LogEventLevel.Warning, FeatureLog.LevelSwitch.MinimumLevel);
}
