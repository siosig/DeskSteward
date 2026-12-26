using System.Globalization;
using System.Text;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Abstractions.Overlays;
using WindowsMetrics.Services.Abstractions.Power;
using WindowsMetrics.Services.Abstractions.Priority;
using WindowsMetrics.Services.Diagnostics;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Services.Power;
using WindowsMetrics.Services.Priority;
using WindowsMetrics.Services.StartupApps;

namespace WindowsMetrics.Services.Features;

/// <summary>The collaborators of the feature host, grouped so that its constructor stays readable.</summary>
public sealed record FeatureHostServices(
    ImeOverlayFeature Overlays,
    RulesFeature Rules,
    HotkeyService Hotkeys,
    IPowerModeService PowerMode,
    PowerModeBackup PowerBackup,
    IPowerToggleListener PowerToggle,
    IIndicatorWindow Indicator,
    ProcessPriorityMonitor PriorityMonitor,
    IProcessPriorityService Priority,
    StartupAppService StartupApps);

/// <summary>
/// Runs the integrated features. The settings object is read and written on the feature thread only;
/// other threads get copies.
/// </summary>
public sealed class FeatureHost : IFeatureHost, ITrayFeatures, IFeatureCommands
{
    private static readonly TimeSpan SessionEndTimeout = TimeSpan.FromSeconds(2);
    private static readonly CompositeFormat PowerModeBalloon = CompositeFormat.Parse(UiStrings.PowerMode_Balloon);

    private readonly IFeatureDispatcher _dispatcher;
    private readonly IFeatureSettingsStore _store;
    private readonly IKurokoGuard _guard;
    private readonly FeatureHostServices _services;
    private readonly PowerModeController _power;
    private readonly PriorityRuleController _priorityRules;

    private FeatureSettings _settings = new();
    private volatile FeatureSettings _snapshot = new();
    private volatile FeatureStatus _status = new(IsKurokoRunning: false);
    private bool _autoStartDone;
    private bool _stopped;

    public FeatureHost(
        IFeatureDispatcher dispatcher, IFeatureSettingsStore store, IKurokoGuard guard, FeatureHostServices services)
    {
        _dispatcher = dispatcher;
        _store = store;
        _guard = guard;
        _services = services;
        _power = new PowerModeController(
            services.PowerMode,
            services.PowerBackup,
            services.Indicator,
            () => _settings.MouseCursorIndicator.IsVisible && !_status.IsKurokoRunning,
            Notify);
        _priorityRules = new PriorityRuleController(
            () => _settings, SaveAndSync, services.PriorityMonitor, services.Priority);
    }

    public event Action? StatusChanged;

    public event Action<string>? NotificationRequested;

    public FeatureStatus Status => _status;

    public DesktopPinStatusSnapshot DesktopPinStatus => _services.Rules.DesktopPinStatus;

    public StartupAppStatusSnapshot StartupAppStatus => _services.StartupApps.Status;

    public int AccessDeniedCount => _services.Priority.AccessDeniedCount;

    public Task StartAsync() => _dispatcher.InvokeAsync(() =>
    {
        _stopped = false;
        Guarded("load settings", () =>
        {
            _settings = _store.Load();
            FeatureLog.SetLevel(_settings.LogLevel);
            _snapshot = _settings.Clone();
        });
        Guarded("restore the power mode", _power.RestoreOnStartup);
        Guarded("listen for /powertoggle", () => _services.PowerToggle.Start(
            () => _dispatcher.Post(TogglePowerModeAndNotify)));
        _services.Overlays.PositionCommitted += SavePosition;
        _services.Rules.DesktopPinStatusChanged += RaiseStatusChanged;
        _services.StartupApps.StatusChanged += RaiseStatusChanged;
        Guarded("sync features", SyncFeatures);
        Guarded("start the startup apps", StartStartupApps);
        RunAutoStartOnce();
    });

    public Task StopAsync() => _dispatcher.InvokeAsync(Stop);

    public void StopForSessionEnd()
    {
        if (!_dispatcher.InvokeAsync(Stop).Wait(SessionEndTimeout))
        {
            FeatureLog.App.Warning("The features did not stop within {Timeout}", SessionEndTimeout);
        }
    }

    public FeatureSettings GetSettingsSnapshot() => _snapshot.Clone();

    public Task ApplyAsync(Action<FeatureSettings> edit) => _dispatcher.InvokeAsync(() => Change(edit));

    public void RequestDesktopPinProbe() => _dispatcher.Post(_services.Rules.RequestProbe);

    public Task<IReadOnlyList<bool>> ProbeRuleAccessibilityAsync(IReadOnlyList<ProcessPriorityRule> rules) =>
        _dispatcher.InvokeAsync(() => _priorityRules.ProbeAccessibility(rules));

    public Task<IReadOnlyList<string>> GetRunningProcessNamesAsync() =>
        Task.Run(_services.Priority.GetRunningProcessNames);

    public Task<PlacementCapture> CapturePlacementAsync(string exePath) => _services.StartupApps.CaptureAsync(exePath);

    public TrayFeatureState GetTrayState()
    {
        FeatureSettings settings = _snapshot;
        return new TrayFeatureState(
            settings.MouseCursorIndicator.IsVisible,
            settings.BackgroundImage.IsVisible,
            _services.PowerMode.GetCurrent(),
            TrayHotkeys(settings));
    }

    public void ToggleIndicator() => _dispatcher.Post(ToggleIndicatorVisible);

    public void ToggleBackgroundImage() => _dispatcher.Post(ToggleBackgroundImageVisible);

    public void SetPowerMode(PowerMode mode) => _dispatcher.Post(() =>
    {
        _power.Set(mode);
        // Said even from the menu: with the IME off the indicator is hidden and the new color is not seen.
        Notify(string.Format(CultureInfo.CurrentCulture, PowerModeBalloon, PowerModeNames.GetDisplayName(mode)));
    });

    public void RunHotkey(HotkeyEntry entry) => _dispatcher.Post(() => _services.Hotkeys.Execute(entry));

    public void ToggleIndicatorVisible() =>
        Change(s => s.MouseCursorIndicator.IsVisible = !s.MouseCursorIndicator.IsVisible);

    public void ToggleBackgroundImageVisible() =>
        Change(s => s.BackgroundImage.IsVisible = !s.BackgroundImage.IsVisible);

    public void TogglePixelDetection() =>
        Change(s => s.PixelVerificationIntervalMs = s.PixelVerificationIntervalMs == 0 ? 2000 : 0);

    public void ReloadSettings()
    {
        _settings = _store.Load();
        FeatureLog.SetLevel(_settings.LogLevel);
        _snapshot = _settings.Clone();
        SyncFeatures();
    }

    public void TogglePowerModeAndNotify() => _power.ToggleAndNotify();

    public void ApplyHighPerformancePower() => _power.Set(PowerMode.BestPerformance);

    public void RestorePowerBackup() => _power.RestoreBackup();

    public void SetRuleEnabled(string processName, bool enabled) =>
        _priorityRules.SetRuleEnabled(processName, enabled);

    public void PauseAllRules() => _priorityRules.PauseAll();

    private List<TrayHotkey> TrayHotkeys(FeatureSettings settings) =>
        !settings.Features.Hotkeys || _status.IsKurokoRunning
            ? []
            : [.. settings.HotkeySettings.Hotkeys
                .Where(h => h.TrayMenu && !h.Disable)
                .Select(h => new TrayHotkey(h.DisplayName.Length == 0 ? UiStrings.Tray_Untitled : h.DisplayName, h.Clone()))];

    private void Notify(string message) => NotificationRequested?.Invoke(message);

    private void RaiseStatusChanged() => StatusChanged?.Invoke();

    // Feature thread only.
    private void Change(Action<FeatureSettings> edit)
    {
        edit(_settings);
        _settings.Clamp();
        SaveAndSync();
    }

    private void SaveAndSync()
    {
        if (!_store.Save(_settings))
        {
            Notify(UiStrings.Settings_SaveFailed);
        }

        FeatureLog.SetLevel(_settings.LogLevel);
        _snapshot = _settings.Clone();
        SyncFeatures();
    }

    private void SavePosition(BackgroundImagePosition position) =>
        Change(s => s.BackgroundImage.Position = position);

    // Called only from StartAsync: enabling the feature later takes effect at the next start of this app.
    private void StartStartupApps()
    {
        if (!_status.IsKurokoRunning && _settings.Features.StartupApps)
        {
            _services.StartupApps.Start(_settings.StartupApps);
        }
    }

    // Entries marked for automatic execution run once, when this app starts.
    private void RunAutoStartOnce()
    {
        if (_autoStartDone || !_services.Hotkeys.IsRunning)
        {
            return;
        }
        _autoStartDone = true;
        Guarded("run the automatic hotkeys", _services.Hotkeys.RunAutoStartEntries);
    }

    private void Stop()
    {
        if (_stopped)
        {
            return;
        }
        _stopped = true;
        _services.Overlays.PositionCommitted -= SavePosition;
        _services.Rules.DesktopPinStatusChanged -= RaiseStatusChanged;
        _services.StartupApps.StatusChanged -= RaiseStatusChanged;
        Guarded("stop listening for /powertoggle", _services.PowerToggle.Dispose);
        Guarded("stop the hotkeys", _services.Hotkeys.Stop);
        Guarded("stop the startup apps", _services.StartupApps.Dispose);
        Guarded("stop the rules", _services.Rules.Stop);
        Guarded("delete the power mode backup", _services.PowerBackup.Delete);
        Guarded("stop the overlays", _services.Overlays.Dispose);
        Guarded("release the Kuroko mutex", _guard.Release);
    }

    // Brings what is running in line with the settings.
    private void SyncFeatures()
    {
        bool isKurokoRunning = false;
        if (NeedsRunning(_settings))
        {
            isKurokoRunning = !_guard.TryHold();
        }
        else
        {
            _guard.Release();
        }

        bool wasKurokoRunning = _status.IsKurokoRunning;
        _status = new FeatureStatus(isKurokoRunning);
        bool allowed = !isKurokoRunning;

        Guarded("indicator and background image", () => _services.Overlays.Sync(_settings, allowed, _power.Current));
        Guarded("rules", () => _services.Rules.Sync(_settings, allowed));
        Guarded("hotkeys", () => SyncHotkeys(allowed && _settings.Features.Hotkeys));

        if (isKurokoRunning && !wasKurokoRunning)
        {
            Notify(UiStrings.Features_KurokoRunning);
        }

        RaiseStatusChanged();
    }

    private void SyncHotkeys(bool enabled)
    {
        HotkeyService hotkeys = _services.Hotkeys;
        if (!enabled)
        {
            if (hotkeys.IsRunning)
            {
                hotkeys.Stop();
            }
        }
        else if (hotkeys.IsRunning)
        {
            hotkeys.Reload(_settings.HotkeySettings.Clone());
        }
        else
        {
            hotkeys.Start(_settings.HotkeySettings.Clone());
        }
    }

    private static bool NeedsRunning(FeatureSettings settings) =>
        settings.MouseCursorIndicator.IsVisible
        || settings.BackgroundImage.IsVisible
        || settings.Features.ProcessPriority
        || settings.Features.DesktopPins
        || settings.Features.StartupApps
        || settings.Features.Hotkeys;

    // One failing step must not stop the others, and no failure may reach the metrics display.
    private static void Guarded(string step, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            FeatureLog.App.Error(ex, "Feature step failed: {Step}", step);
        }
    }
}
