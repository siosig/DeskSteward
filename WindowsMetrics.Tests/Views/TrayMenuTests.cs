using System.Windows.Forms;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Views.Shell;

namespace WindowsMetrics.Tests.Views;

public sealed class TrayMenuTests
{
    private readonly FakeTrayFeatures _features = new();
    private int _settingsOpened;
    private int _exits;

    private TrayMenu Create() => new(_features, () => _settingsOpened++, () => _exits++);

    [Fact]
    public void Items_AreInTheContractOrder()
    {
        using TrayMenu menu = Create();

        var texts = menu.Menu.Items.Cast<ToolStripItem>()
            .Select(i => i is ToolStripSeparator ? "-" : i.Text)
            .ToArray();

        Assert.Equal(
            [UiStrings.Tray_ToggleIndicator, UiStrings.Tray_ToggleBackgroundImage, "-", UiStrings.PowerMode_Title, UiStrings.Tray_Hotkeys, "-", "Settings", "-", "Exit"],
            texts);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Refresh_ShowsTheState(bool indicator, bool background)
    {
        _features.State = new TrayFeatureState(indicator, background, PowerMode.Balanced, []);
        using TrayMenu menu = Create();

        menu.Refresh();

        Assert.Equal(indicator, ((ToolStripMenuItem)menu.Menu.Items[0]).Checked);
        Assert.Equal(background, ((ToolStripMenuItem)menu.Menu.Items[1]).Checked);
    }

    [Fact]
    public void Clicks_CallTheMatchingOperation()
    {
        using TrayMenu menu = Create();

        foreach (var index in new[] { 0, 1, 6, 8 })
        {
            menu.Menu.Items[index].PerformClick();
        }

        Assert.Equal(1, _features.IndicatorToggles);
        Assert.Equal(1, _features.BackgroundToggles);
        Assert.Equal(1, _settingsOpened);
        Assert.Equal(1, _exits);
    }

    [Fact]
    public void Refresh_ChecksTheCurrentPowerModeAndListsHotkeys()
    {
        var entry = new HotkeyEntry { Note = "note" };
        _features.State = new TrayFeatureState(false, false, PowerMode.BestPerformance, [new TrayHotkey("note", entry)]);
        using TrayMenu menu = Create();

        menu.Refresh();

        var power = (ToolStripMenuItem)menu.Menu.Items[3];
        Assert.Equal(
            [false, false, true],
            power.DropDownItems.Cast<ToolStripMenuItem>().Select(i => i.Checked));
        var hotkeys = (ToolStripMenuItem)menu.Menu.Items[4];
        Assert.Equal("note", Assert.Single(hotkeys.DropDownItems.Cast<ToolStripItem>()).Text);
    }

    [Fact]
    public void Refresh_HidesTheHotkeyItemWhenThereAreNone()
    {
        using TrayMenu menu = Create();

        menu.Refresh();

        Assert.False(menu.Menu.Items[4].Available);
    }

    private sealed class FakeTrayFeatures : ITrayFeatures
    {
        public TrayFeatureState State { get; set; } = new(false, false, PowerMode.Balanced, []);

        public int IndicatorToggles { get; private set; }

        public int BackgroundToggles { get; private set; }

        public event Action<string>? NotificationRequested
        {
            add { }
            remove { }
        }

        public TrayFeatureState GetTrayState() => State;

        public void ToggleIndicator() => IndicatorToggles++;

        public void ToggleBackgroundImage() => BackgroundToggles++;

        public void SetPowerMode(PowerMode mode)
        {
        }

        public void RunHotkey(HotkeyEntry entry)
        {
        }
    }
}
