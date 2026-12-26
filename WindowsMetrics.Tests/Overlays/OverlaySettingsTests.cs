using System.Text.Json;
using WindowsMetrics.Models.Overlays;

namespace WindowsMetrics.Tests.Overlays;

public sealed class OverlaySettingsTests
{
    [Fact]
    public void BackgroundImageSettings_Defaults_MatchPreFeatureAppearance()
    {
        var s = new BackgroundImageSettings();

        Assert.False(s.IsVisible);
        Assert.Equal(128.0, s.Size);
        Assert.Equal(1.0, s.Opacity);
        Assert.Equal(string.Empty, s.ImagePath);
        Assert.Null(s.Position);
    }

    [Fact]
    public void MouseCursorIndicatorSettings_Defaults_IsHidden()
    {
        var s = new MouseCursorIndicatorSettings();

        Assert.False(s.IsVisible);
        Assert.Equal(34.0, s.Size);
        Assert.Equal(0.9, s.Opacity);
        Assert.Equal(15.0, s.OffsetX);
        Assert.Equal(15.0, s.OffsetY);
    }

    [Fact]
    public void BackgroundImageSettings_Clone_IsIndependentCopy()
    {
        var original = new BackgroundImageSettings
        {
            IsVisible = true,
            Size = 200,
            Opacity = 0.5,
            ImagePath = "C:\\images\\custom.png",
            Position = new BackgroundImagePosition("DISPLAY1", BackgroundImageAnchor.BottomRight, 24, 16),
        };
        string json = JsonSerializer.Serialize(original);

        BackgroundImageSettings clone = original.Clone();

        Assert.NotSame(original, clone);
        Assert.Equal(json, JsonSerializer.Serialize(clone));
        clone.Size = 64;
        clone.Position = null;
        Assert.Equal(json, JsonSerializer.Serialize(original));
    }

    [Fact]
    public void MouseCursorIndicatorSettings_Clone_IsIndependentCopy()
    {
        var original = new MouseCursorIndicatorSettings { IsVisible = true, Size = 50, Opacity = 0.4, OffsetX = 1, OffsetY = 2 };
        string json = JsonSerializer.Serialize(original);

        MouseCursorIndicatorSettings clone = original.Clone();

        Assert.NotSame(original, clone);
        Assert.Equal(json, JsonSerializer.Serialize(clone));
        clone.Size = 60;
        Assert.Equal(json, JsonSerializer.Serialize(original));
    }
}
