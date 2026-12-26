using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Ime;
using WindowsMetrics.Services.Overlays;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Overlays;

public sealed class OverlayControllerTests
{
    private static readonly LanguageInfo ImeOn = new(LanguageType.Japanese, true);

    private readonly CallLog _log = new();
    private readonly FeatureSettings _settings = new();
    private readonly OverlayController _controller;

    public OverlayControllerTests() =>
        _controller = new OverlayController(
            new FakeIndicatorWindow(_log), new FakeBackgroundImageWindow(_log), () => _settings);

    [Theory]
    [InlineData(LanguageType.Japanese, true, true, true, "indicator.Show", "background.Show")]
    [InlineData(LanguageType.Japanese, false, true, true, "indicator.Hide", "background.Hide")]
    [InlineData(LanguageType.Japanese, true, false, true, "indicator.Hide", "background.Show")]
    [InlineData(LanguageType.Japanese, true, true, false, "indicator.Show", "background.Hide")]
    [InlineData(LanguageType.English, true, true, true, "indicator.Hide", "background.Hide")]
    public void ApplyVisibility_DecidesEachWindowIndependently(
        LanguageType language, bool imeOn, bool indicator, bool background, string expectedIndicator, string expectedBackground)
    {
        _settings.MouseCursorIndicator.IsVisible = indicator;
        _settings.BackgroundImage.IsVisible = background;

        _controller.ApplyVisibility(new LanguageInfo(language, imeOn));

        Assert.Equal([expectedIndicator, expectedBackground], _log.Calls);
    }

    [Fact]
    public void ApplyIndicatorSettings_AppliesSettingsThenText()
    {
        _settings.ImeOnText = "あ";

        _controller.ApplyIndicatorSettings(_settings);
        _controller.ApplyBackgroundImageSettings(_settings);

        Assert.Equal(["indicator.ApplySettings", "indicator.SetText(あ)", "background.ApplySettings"], _log.Calls);
    }

    [Fact]
    public void SetIndicatorVisible_False_HidesOnlyTheIndicator()
    {
        _settings.MouseCursorIndicator.IsVisible = true;

        _controller.SetIndicatorVisible(false, ImeOn);

        Assert.False(_settings.MouseCursorIndicator.IsVisible);
        Assert.Equal(["indicator.Hide"], _log.Calls);
    }

    [Fact]
    public void SetIndicatorVisible_True_ReevaluatesVisibility()
    {
        _settings.BackgroundImage.IsVisible = false;

        _controller.SetIndicatorVisible(true, ImeOn);

        Assert.True(_settings.MouseCursorIndicator.IsVisible);
        Assert.Equal(["indicator.Show", "background.Hide"], _log.Calls);
    }

    [Fact]
    public void SetBackgroundImageVisible_ReevaluatesVisibility()
    {
        _settings.MouseCursorIndicator.IsVisible = true;

        _controller.SetBackgroundImageVisible(true, ImeOn);

        Assert.True(_settings.BackgroundImage.IsVisible);
        Assert.Equal(["indicator.Show", "background.Show"], _log.Calls);
    }
}
