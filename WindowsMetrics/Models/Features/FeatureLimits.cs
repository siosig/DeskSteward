namespace WindowsMetrics.Models.Features;

public static class FeatureLimits
{
    public const int MaxPriorityRules = 30;
    public const int MaxDesktopPinRules = 30;
    public const int MaxStartupApps = 30;
    public const int MaxHotkeys = 256;
    public const int MaxHotkeyCategories = 32;
    public const int MaxForegroundExcludeProcesses = 32;
    public const int MaxIndicatorTextChars = 8;
    public const int MinPollingIntervalSeconds = 1;
    public const int MaxPollingIntervalSeconds = 1800;
    public const int BackgroundImageMinSize = 32;
    public const int BackgroundImageMaxSize = 512;
    public const double BackgroundImageMaxPositionOffset = 100000.0;
}
