using DeskSteward.Models.Features;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Models.Localization;

namespace DeskSteward.ViewModels.Settings;

public sealed record HotkeyRow(string Shortcut, string Action, string Comment);

/// <summary>The Hotkeys tab: the switch and the list of global hotkeys.</summary>
public sealed class HotkeysPageViewModel(ISettingsDialogs dialogs) : ListPageViewModel<HotkeyEntry, HotkeyRow>
{
    protected override int MaxItems => FeatureLimits.MaxHotkeys;

    public override void Load(FeatureSettings snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        IsFeatureEnabled = snapshot.Features.Hotkeys;
        ResetItems(snapshot.HotkeySettings.Hotkeys.Select(entry => entry.Clone()));
    }

    public override Action<FeatureSettings> CaptureEdit()
    {
        bool isEnabled = IsFeatureEnabled;
        HotkeyEntry[] entries = [.. Items.Select(entry => entry.Clone())];
        return settings =>
        {
            settings.Features.Hotkeys = isEnabled;
            settings.HotkeySettings.Hotkeys = [.. entries.Select(entry => entry.Clone())];
        };
    }

    protected override HotkeyEntry? CreateItem() => dialogs.EditHotkey(null);

    protected override HotkeyEntry? EditItem(HotkeyEntry existing) => dialogs.EditHotkey(existing);

    protected override HotkeyRow ToRow(HotkeyEntry item) =>
        new(HotkeyDisplayText.DescribeHotkey(item), HotkeyDisplayText.DescribeAction(item), item.Note);

    protected override void OnLimitReached() => dialogs.ShowMessage(UiStrings.Hotkeys_LimitReached);
}
