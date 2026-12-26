using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Power;

namespace WindowsMetrics.Models.Features;

public sealed record FeatureStatus(bool IsKurokoRunning);

public sealed record TrayHotkey(string Label, HotkeyEntry Entry);

public sealed record TrayFeatureState(
    bool IsIndicatorEnabled,
    bool IsBackgroundImageEnabled,
    PowerMode PowerMode,
    IReadOnlyList<TrayHotkey> Hotkeys);
