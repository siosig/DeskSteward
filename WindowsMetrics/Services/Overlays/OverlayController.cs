using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Ime;
using WindowsMetrics.Services.Abstractions.Overlays;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Overlays;

/// <summary>Show/hide and settings application for the cursor-following indicator and the background image.</summary>
public sealed class OverlayController(
    IIndicatorWindow indicator, IBackgroundImageWindow background, Func<FeatureSettings> settings)
{
    /// <summary>Single path for the display decision.</summary>
    public void ApplyVisibility(LanguageInfo info)
    {
        bool imeOn = info.Language == LanguageType.Japanese && info.IsImeOn;
        FeatureSettings current = settings();

        bool indicatorEnabled = current.MouseCursorIndicator.IsVisible;
        FeatureLog.App.Debug("ApplyVisibility: lang={Lang} ime={ImeOn} cfgVisible={CfgVisible}", info.Language, info.IsImeOn, indicatorEnabled);
        if (indicatorEnabled && imeOn)
        {
            indicator.Show();
        }
        else
        {
            indicator.Hide();
        }

        // The background image is decided independently of the "show indicator" setting.
        if (current.BackgroundImage.IsVisible && imeOn)
        {
            background.Show();
        }
        else
        {
            background.Hide();
        }
    }

    public void ApplyIndicatorSettings(FeatureSettings source)
    {
        indicator.ApplySettings(source.MouseCursorIndicator);
        indicator.SetText(source.ImeOnText);
    }

    public void ApplyBackgroundImageSettings(FeatureSettings source) => background.ApplySettings(source.BackgroundImage);

    /// <summary>Changes the running value only; the caller saves the settings.</summary>
    public void SetIndicatorVisible(bool visible, LanguageInfo current)
    {
        settings().MouseCursorIndicator.IsVisible = visible;

        if (visible)
        {
            ApplyVisibility(current);
        }
        else
        {
            indicator.Hide();
        }
    }

    /// <summary>Changes the running value only; the caller saves the settings.</summary>
    public void SetBackgroundImageVisible(bool visible, LanguageInfo current)
    {
        settings().BackgroundImage.IsVisible = visible;
        ApplyVisibility(current);
    }
}
