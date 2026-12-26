using DeskSteward.Models.Hotkeys;
using DeskSteward.Models.Power;

namespace DeskSteward.Models.Features;

public sealed record FeatureStatus(bool IsKurokoRunning);

public sealed record TrayHotkey(string Label, HotkeyEntry Entry);

public sealed record TrayFeatureState(
    bool IsIndicatorEnabled,
    bool IsBackgroundImageEnabled,
    PowerMode PowerMode,
    IReadOnlyList<TrayHotkey> Hotkeys);
