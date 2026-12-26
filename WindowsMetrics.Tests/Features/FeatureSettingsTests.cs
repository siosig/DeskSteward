using System.Text.Json;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Tests.Features;

public sealed class FeatureSettingsTests
{
    [Fact]
    public void Defaults_EverythingIsOff()
    {
        var settings = new FeatureSettings();

        Assert.False(settings.Features.ProcessPriority);
        Assert.False(settings.Features.DesktopPins);
        Assert.False(settings.Features.StartupApps);
        Assert.False(settings.Features.Hotkeys);
        Assert.False(settings.MouseCursorIndicator.IsVisible);
        Assert.False(settings.BackgroundImage.IsVisible);
    }

    [Theory]
    [InlineData(10, 20)]
    [InlineData(20, 20)]
    [InlineData(100, 100)]
    [InlineData(101, 100)]
    public void Clamp_IndicatorSize(double input, double expected)
    {
        var settings = new FeatureSettings();
        settings.MouseCursorIndicator.Size = input;

        settings.Clamp();

        Assert.Equal(expected, settings.MouseCursorIndicator.Size);
    }

    [Theory]
    [InlineData("   ", "あ")]
    [InlineData(" ab ", "ab")]
    [InlineData("123456789", "12345678")]
    public void Clamp_ImeText(string input, string expected)
    {
        var settings = new FeatureSettings { ImeOnText = input };

        settings.Clamp();

        Assert.Equal(expected, settings.ImeOnText);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1801, 1800)]
    public void Clamp_PollingInterval(int input, int expected)
    {
        var settings = new FeatureSettings { PollingIntervalSeconds = input };

        settings.Clamp();

        Assert.Equal(expected, settings.PollingIntervalSeconds);
    }

    [Fact]
    public void Clamp_DropsNullsAndExtraEntries()
    {
        var settings = new FeatureSettings
        {
            ProcessPriorityRules = [.. Enumerable.Range(0, 31).Select(i => new ProcessPriorityRule { ProcessName = $"p{i}", MaxBackoffExponent = 99 })],
            DesktopPinRules = [null!, .. Enumerable.Range(0, 31).Select(i => new DesktopPinRule { ProcessName = $"d{i}" })],
            StartupApps = null!,
        };
        settings.HotkeySettings.Hotkeys = [.. Enumerable.Range(0, 257).Select(_ => new HotkeyEntry { Category = 40 })];

        settings.Clamp();

        Assert.Equal(30, settings.ProcessPriorityRules.Count);
        Assert.All(settings.ProcessPriorityRules, r => Assert.Equal(10, r.MaxBackoffExponent));
        Assert.Equal(30, settings.DesktopPinRules.Count);
        Assert.Empty(settings.StartupApps);
        Assert.Equal(256, settings.HotkeySettings.Hotkeys.Count);
        Assert.All(settings.HotkeySettings.Hotkeys, h => Assert.Equal(0, h.Category));
    }

    [Fact]
    public void Clamp_Placement()
    {
        var settings = new FeatureSettings
        {
            StartupApps =
            [
                new StartupApp { ExePath = @"C:\a.exe", Placement = new WindowPlacement { Width = 0, Height = 10 } },
                new StartupApp { ExePath = @"C:\b.exe", Placement = new WindowPlacement { Width = 10, Height = 10, Desktop = -1 } },
            ],
        };

        settings.Clamp();

        Assert.Null(settings.StartupApps[0].Placement);
        Assert.Equal(0, settings.StartupApps[1].Placement!.Desktop);
    }

    [Fact]
    public void Clamp_BackgroundImage()
    {
        var settings = new FeatureSettings();
        settings.BackgroundImage.Size = 1000;
        settings.BackgroundImage.ImagePath = "  x.png  ";
        settings.BackgroundImage.Position = new BackgroundImagePosition(" m ", BackgroundImageAnchor.TopLeft, -5, 200000);

        settings.Clamp();

        Assert.Equal(512, settings.BackgroundImage.Size);
        Assert.Equal("x.png", settings.BackgroundImage.ImagePath);
        Assert.Equal(new BackgroundImagePosition("m", BackgroundImageAnchor.TopLeft, 0, 100000), settings.BackgroundImage.Position);
    }

    [Fact]
    public void Clamp_NonFinitePositionBecomesNull()
    {
        var settings = new FeatureSettings();
        settings.BackgroundImage.Position = new BackgroundImagePosition("m", BackgroundImageAnchor.TopLeft, double.NaN, 0);

        settings.Clamp();

        Assert.Null(settings.BackgroundImage.Position);
    }

    [Fact]
    public void Clone_IsDeepAndKeepsTheSameJson()
    {
        var settings = new FeatureSettings
        {
            ProcessPriorityRules = [new ProcessPriorityRule { ProcessName = "a" }],
            DesktopPinRules = [new DesktopPinRule { ProcessName = "b" }],
            StartupApps = [new StartupApp { ExePath = @"C:\c.exe" }],
        };
        settings.HotkeySettings.Hotkeys.Add(new HotkeyEntry { Note = "n" });

        FeatureSettings clone = settings.Clone();

        Assert.Equal(JsonSerializer.Serialize(settings), JsonSerializer.Serialize(clone));
        clone.ProcessPriorityRules[0].ProcessName = "changed";
        clone.HotkeySettings.Hotkeys[0].Note = "changed";
        Assert.Equal("a", settings.ProcessPriorityRules[0].ProcessName);
        Assert.Equal("n", settings.HotkeySettings.Hotkeys[0].Note);
    }
}
