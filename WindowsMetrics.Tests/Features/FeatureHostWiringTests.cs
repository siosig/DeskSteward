using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Features;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Features;

public sealed class FeatureHostWiringTests : IDisposable
{
    private readonly FeatureHostHarness _harness = new();

    private FeatureHost Host => _harness.Host;

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Hotkeys_Disabled_DoNotHookAndAreNotInTheTray()
    {
        AddHotkey(trayMenu: true);

        await Host.StartAsync();

        Assert.Equal(0, _harness.HotkeyKeyboard.LeaseCount);
        Assert.Empty(Host.GetTrayState().Hotkeys);
    }

    [Fact]
    public async Task Hotkeys_Enabled_HookAndListTrayEntries_ReleaseWhenDisabled()
    {
        _harness.Store.Stored.Features.Hotkeys = true;
        AddHotkey(trayMenu: true);

        await Host.StartAsync();

        Assert.Equal(1, _harness.HotkeyKeyboard.LeaseCount);
        Assert.Equal("note", Assert.Single(Host.GetTrayState().Hotkeys).Label);

        await Host.ApplyAsync(s => s.Features.Hotkeys = false);

        Assert.Equal(0, _harness.HotkeyKeyboard.LeaseCount);
    }

    [Fact]
    public async Task PowerCommands_WorkWithEveryFeatureOff()
    {
        await Host.StartAsync();
        var notifications = new List<string>();
        Host.NotificationRequested += notifications.Add;

        Host.TogglePowerModeAndNotify();

        Assert.Contains("power.Toggle", _harness.Log.Calls);
        Assert.Single(notifications);
    }

    [Fact]
    public async Task PowerToggleSignal_TogglesTheMode()
    {
        await Host.StartAsync();

        _harness.PowerToggle.Signaled!();

        Assert.Contains("power.Toggle", _harness.Log.Calls);
    }

    [Fact]
    public async Task Start_RestoresABackedUpPowerMode()
    {
        _harness.Backup.Save(PowerMode.BestPowerEfficiency);

        await Host.StartAsync();

        Assert.Equal(PowerMode.BestPowerEfficiency, _harness.Power.Mode);
        Assert.False(_harness.Backup.TryLoad(out _));
    }

    [Fact]
    public async Task Stop_DeletesTheBackupAndStopsListening()
    {
        await Host.StartAsync();
        Host.SetPowerMode(PowerMode.BestPerformance);

        await Host.StopAsync();

        Assert.False(_harness.Backup.TryLoad(out _));
        Assert.True(_harness.PowerToggle.Disposed);
    }

    [Fact]
    public async Task DesktopPins_Enabled_SubscribeToTheForeground()
    {
        _harness.Store.Stored.Features.DesktopPins = true;
        _harness.Store.Stored.DesktopPinRules.Add(new DesktopPinRule { ProcessName = "notepad" });

        await Host.StartAsync();

        Assert.NotNull(_harness.Foreground.Changed);
    }

    [Fact]
    public async Task Rules_Disabled_DoNotSubscribe()
    {
        _harness.Store.Stored.ProcessPriorityRules.Add(new ProcessPriorityRule { ProcessName = "a" });

        await Host.StartAsync();

        Assert.Null(_harness.Foreground.Changed);
    }

    [Fact]
    public async Task PauseAllRules_SavesTheDisabledRules()
    {
        _harness.Store.Stored.ProcessPriorityRules.Add(new ProcessPriorityRule { ProcessName = "a" });
        await Host.StartAsync();

        Host.PauseAllRules();

        Assert.All(_harness.Store.Stored.ProcessPriorityRules, r => Assert.False(r.IsEnabled));
    }

    [Fact]
    public async Task KurokoRunning_ListsNoHotkeysInTheTray()
    {
        _harness.Store.Stored.Features.Hotkeys = true;
        _harness.Guard.KurokoRunning = true;
        AddHotkey(trayMenu: true);

        await Host.StartAsync();

        Assert.Empty(Host.GetTrayState().Hotkeys);
    }

    [Fact]
    public async Task PausingRules_DoesNotChangeTheObjectsTheMonitorHolds()
    {
        _harness.Store.Stored.Features.ProcessPriority = true;
        _harness.Store.Stored.ProcessPriorityRules.Add(new ProcessPriorityRule { ProcessName = "a" });
        await Host.StartAsync();

        Host.PauseAllRules();
        Host.PauseAllRules();

        Assert.False(Assert.Single(Host.GetSettingsSnapshot().ProcessPriorityRules).IsEnabled);
        Assert.InRange(_harness.PriorityMonitor.RuntimeStatesCount, 0, 1);
    }

    private void AddHotkey(bool trayMenu) => _harness.Store.Stored.HotkeySettings.Hotkeys.Add(
        new HotkeyEntry { Note = "note", Exe = "notepad.exe", TrayMenu = trayMenu });
}
