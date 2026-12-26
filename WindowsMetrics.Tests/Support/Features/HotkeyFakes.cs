using System.Diagnostics;
using System.Globalization;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Input;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Abstractions.Hotkeys;
using WindowsMetrics.Services.Abstractions.Input;
using WindowsMetrics.Services.Abstractions.Windows;
using WindowsMetrics.Services.Hotkeys;

namespace WindowsMetrics.Tests.Support.Features;

/// <summary>Keyboard hook that keeps the key-down callback so that a test can press keys.</summary>
internal sealed class HotkeyKeyboardHook : IKeyboardHook
{
    private Action<HotkeyPress>? _keyDown;

    public bool AcquireSucceeds { get; set; } = true;

    public int AcquireCount { get; private set; }

    public int LeaseCount { get; private set; }

    public bool IsRunning => LeaseCount > 0;

    public bool HasKeyDownCallback => _keyDown is not null;

    public void Press(int virtualKey, int modifiers) => _keyDown?.Invoke(new HotkeyPress(virtualKey, modifiers));

    public IDisposable? Acquire()
    {
        if (!AcquireSucceeds)
        {
            return null;
        }

        AcquireCount++;
        LeaseCount++;
        return new FakeLease(() => LeaseCount--);
    }

    public void SetKeyDownCallback(Action<HotkeyPress>? callback) => _keyDown = callback;

    public void SetImeKeyCallback(Action<int>? callback)
    {
    }

    public void SetLanguageSwitchCallback(Action? callback)
    {
    }

    public void SetControlKeyCallback(Action<bool>? callback)
    {
    }

    public void ResetControlKeyState()
    {
    }
}

internal sealed class HotkeyCommandExecutor(List<string> log) : ICommandExecutor
{
    public Dictionary<int, CommandError> Results { get; } = [];

    public Action<int>? OnExecute { get; set; }

    public CommandError? Execute(int id, string args)
    {
        log.Add($"Executor.Execute({id},{args})");
        OnExecute?.Invoke(id);
        return Results.TryGetValue(id, out CommandError error) ? error : null;
    }
}

internal sealed class HotkeyWindowFinder(List<string> log) : IWindowFinder
{
    public nint ExistingWindow { get; set; }

    public bool BringToFrontResult { get; set; } = true;

    public nint FindWindowByExeName(string exeFullPathOrName)
    {
        log.Add($"Windows.Find({exeFullPathOrName})");
        return ExistingWindow;
    }

    public bool BringWindowToFront(nint hwnd)
    {
        log.Add($"Windows.BringToFront({hwnd})");
        return BringToFrontResult;
    }

    public string GetProcessNameByHwnd(nint hwnd) => string.Empty;

    public (nint Hwnd, string ProcessName) GetForegroundTarget() => (0, string.Empty);

    public IReadOnlyList<(nint Hwnd, string ProcessName)> GetVisibleWindows() => [];
}

/// <summary>Records the calls of every command category.</summary>
internal sealed class HotkeyRecordingCommands(List<string> log) :
    IVolumeCommands,
    IPowerCommands,
    IWindowCommands,
    IMouseCommands,
    IMediaCommands,
    ITextCommands,
    IProcessCommands,
    IDisplayCommands,
    ISystemCommands,
    IVirtualDesktopCommands,
    IWindowShortcutCommands,
    IFeatureCommands
{
    public CommandSet ToCommandSet() => new()
    {
        Volume = this,
        Power = this,
        Window = this,
        Mouse = this,
        Media = this,
        Text = this,
        Process = this,
        Display = this,
        System = this,
        VirtualDesktop = this,
        WindowShortcut = this,
    };

    private CommandError? Record(string call)
    {
        log.Add(call);
        return null;
    }

    public CommandError? AdjustVolume(float delta) =>
        Record(string.Create(CultureInfo.InvariantCulture, $"Volume.Adjust({delta})"));

    public CommandError? ToggleMute() => Record("Volume.ToggleMute()");

    public CommandError? ExecuteVolumeCommand(string param) => Record($"Volume.Execute({param})");

    public CommandError? Shutdown() => Record("Power.Shutdown()");

    public CommandError? Restart() => Record("Power.Restart()");

    public CommandError? Sleep() => Record("Power.Sleep()");

    public CommandError? LogOff() => Record("Power.LogOff()");

    public CommandError? TurnOffMonitor() => Record("Power.TurnOffMonitor()");

    public CommandError? LockWorkstation() => Record("Power.LockWorkstation()");

    public CommandError? Hibernate() => Record("Power.Hibernate()");

    public CommandError? MinimizeActiveWindow() => Record("Window.Minimize()");

    public CommandError? MaximizeActiveWindow() => Record("Window.Maximize()");

    public CommandError? CloseActiveWindow() => Record("Window.Close()");

    public CommandError? ShowDesktop() => Record("Window.ShowDesktop()");

    public CommandError? ToggleAlwaysOnTop() => Record("Window.ToggleAlwaysOnTop()");

    public CommandError? SetOpacity(int opacity) => Record($"Window.SetOpacity({opacity})");

    public CommandError? CenterWindow() => Record("Window.Center()");

    public CommandError? SwitchToNextWindow() => Record("Window.SwitchToNext()");

    public CommandError? AdjustForegroundOpacityBy(int delta) => Record($"Window.AdjustOpacity({delta})");

    public CommandError? MaximizeAll() => Record("Window.MaximizeAll()");

    public CommandError? SnapToRegion(ScreenEdge region) => Record($"Window.Snap({region})");

    CommandError? IMouseCommands.Execute(int cmdId) => Record($"Mouse.Execute({cmdId})");

    public CommandError? EjectCD(string param) => Record($"Media.EjectCD({param})");

    public CommandError? CloseCD(string param) => Record($"Media.CloseCD({param})");

    public CommandError? PlayPauseCd() => Record("Media.PlayPauseCd()");

    public CommandError? NextTrack() => Record("Media.NextTrack()");

    public CommandError? StopMedia() => Record("Media.Stop()");

    public CommandError? PrevTrack() => Record("Media.PrevTrack()");

    public CommandError? PlayPause() => Record("Media.PlayPause()");

    public CommandError? ExecuteMacro(string macro) => Record($"Text.ExecuteMacro({macro})");

    public CommandError? PasteText(string text) => Record($"Text.PasteText({text})");

    public CommandError? SetClipboardText(string text) => Record($"Text.SetClipboardText({text})");

    public CommandError? KillForegroundProcess() => Record("Process.Kill()");

    public CommandError? SetForegroundProcessPriority(ProcessPriorityClass priorityClass) =>
        Record($"Process.SetPriority({priorityClass})");

    public CommandError? LaunchApp(string exe, string args, string workDir, bool asAdmin = false, int cmdShow = 0) =>
        Record($"Process.Launch({exe}|{args}|{workDir}|{asAdmin}|{cmdShow})");

    public CommandError? RotateDisplay(int degrees) => Record($"Display.Rotate({degrees})");

    CommandError? ISystemCommands.Execute(int cmdId, string param) => Record($"System.Execute({cmdId},{param})");

    public CommandError? SwitchNext() => Record("VirtualDesktop.SwitchNext()");

    public CommandError? SwitchPrevious() => Record("VirtualDesktop.SwitchPrevious()");

    public CommandError? CreateNew() => Record("VirtualDesktop.CreateNew()");

    public CommandError? CloseCurrent() => Record("VirtualDesktop.CloseCurrent()");

    public CommandError? MoveForegroundWindow(int cmdId) => Record($"VirtualDesktop.Move({cmdId})");

    CommandError? IWindowShortcutCommands.Execute(int cmdId) => Record($"WindowShortcut.Execute({cmdId})");

    public void ToggleIndicatorVisible() => log.Add("App.ToggleIndicatorVisible()");

    public void ToggleBackgroundImageVisible() => log.Add("App.ToggleBackgroundImageVisible()");

    public void TogglePixelDetection() => log.Add("App.TogglePixelDetection()");

    public void ReloadSettings() => log.Add("App.ReloadSettings()");

    public void TogglePowerModeAndNotify() => log.Add("App.TogglePowerModeAndNotify()");

    public void ApplyHighPerformancePower() => log.Add("App.ApplyHighPerformancePower()");

    public void RestorePowerBackup() => log.Add("App.RestorePowerBackup()");

    public void SetRuleEnabled(string processName, bool enabled) => log.Add($"App.SetRuleEnabled({processName},{enabled})");

    public void PauseAllRules() => log.Add("App.PauseAllRules()");
}
