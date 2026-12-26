namespace WindowsMetrics.Services.Abstractions.Features;

/// <summary>Operations of the built-in commands 200-222. Called on the feature thread.</summary>
public interface IFeatureCommands
{
    void ToggleIndicatorVisible();

    void ToggleBackgroundImageVisible();

    void TogglePixelDetection();

    void ReloadSettings();

    void TogglePowerModeAndNotify();

    void ApplyHighPerformancePower();

    void RestorePowerBackup();

    void SetRuleEnabled(string processName, bool enabled);

    void PauseAllRules();
}
