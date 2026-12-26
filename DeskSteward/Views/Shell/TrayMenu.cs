using System.Windows.Forms;
using DeskSteward.Models.Features;
using DeskSteward.Models.Localization;
using DeskSteward.Models.Power;
using DeskSteward.Services.Abstractions.Features;

namespace DeskSteward.Views.Shell;

/// <summary>The tray menu. The state shown is read when the menu opens.</summary>
public sealed class TrayMenu : IDisposable
{
    private readonly ITrayFeatures _features;
    private readonly ToolStripMenuItem _indicator;
    private readonly ToolStripMenuItem _background;
    private readonly ToolStripMenuItem _power;
    private readonly ToolStripMenuItem _hotkeys;
    private readonly Dictionary<PowerMode, ToolStripMenuItem> _powerModes = [];

    public TrayMenu(ITrayFeatures features, Action openSettings, Action exit)
    {
        _features = features;
        _indicator = new ToolStripMenuItem(UiStrings.Tray_ToggleIndicator, null, (_, _) => features.ToggleIndicator());
        _background = new ToolStripMenuItem(
            UiStrings.Tray_ToggleBackgroundImage, null, (_, _) => features.ToggleBackgroundImage());

        _power = new ToolStripMenuItem(UiStrings.PowerMode_Title);
        foreach (PowerMode mode in Enum.GetValues<PowerMode>())
        {
            var item = new ToolStripMenuItem(PowerModeNames.GetDisplayName(mode), null, (_, _) => features.SetPowerMode(mode));
            _powerModes[mode] = item;
            _power.DropDownItems.Add(item);
        }
        _hotkeys = new ToolStripMenuItem(UiStrings.Tray_Hotkeys) { Available = false };

        Menu = new ContextMenuStrip();
        Menu.Items.Add(_indicator);
        Menu.Items.Add(_background);
        Menu.Items.Add(new ToolStripSeparator());
        Menu.Items.Add(_power);
        Menu.Items.Add(_hotkeys);
        Menu.Items.Add(new ToolStripSeparator());
        Menu.Items.Add(UiStrings.Tray_Settings, null, (_, _) => openSettings());
        Menu.Items.Add(new ToolStripSeparator());
        Menu.Items.Add(UiStrings.Tray_Exit, null, (_, _) => exit());
        Menu.Opening += (_, _) => Refresh();
    }

    public ContextMenuStrip Menu { get; }

    public void Refresh()
    {
        var state = _features.GetTrayState();
        _indicator.Checked = state.IsIndicatorEnabled;
        _background.Checked = state.IsBackgroundImageEnabled;
        foreach ((PowerMode mode, ToolStripMenuItem item) in _powerModes)
        {
            item.Checked = mode == state.PowerMode;
        }

        _hotkeys.DropDownItems.Clear();
        foreach (TrayHotkey hotkey in state.Hotkeys)
        {
            _hotkeys.DropDownItems.Add(hotkey.Label, null, (_, _) => _features.RunHotkey(hotkey.Entry));
        }
        _hotkeys.Available = state.Hotkeys.Count > 0;
    }

    public void Dispose() => Menu.Dispose();
}
