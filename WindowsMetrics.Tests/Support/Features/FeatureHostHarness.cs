using System.IO;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Input;
using WindowsMetrics.Services.Abstractions.Power;
using WindowsMetrics.Services.DesktopPins;
using WindowsMetrics.Services.Features;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Services.Ime;
using WindowsMetrics.Services.Power;
using WindowsMetrics.Services.Priority;
using WindowsMetrics.Services.StartupApps;
using WindowsMetrics.Tests.DesktopPins.Services;
using WindowsMetrics.Tests.StartupApps.Services;

namespace WindowsMetrics.Tests.Support.Features;

/// <summary>A feature host wired entirely to fakes. State files go to a throwaway directory.</summary>
internal sealed class FeatureHostHarness : IDisposable
{
    private readonly string _stateDirectory =
        Path.Combine(Path.GetTempPath(), $"WindowsMetricsTests_{Guid.NewGuid():N}");

    public FeatureHostHarness()
    {
        var dispatcher = new InlineDispatcher();
        ManualTimeProvider time = Time;
        var monitor = new ImeMonitor(
            new FakeImeDetector(), new FakePixelImeDetector(), Keyboard, new FakeForegroundWatcher(),
            new FakeForegroundWindowInfo(), dispatcher, time);
        Background = new FakeBackgroundImageWindow(Log);
        Power = new FakePowerModeService(Log);
        var indicator = new FakeIndicatorWindow(Log);
        var overlays = new ImeOverlayFeature(
            monitor, Mouse, Keyboard, indicator, Background, new FakePixelImeDetector(), dispatcher);

        var priorityMonitor = PriorityMonitor = new ProcessPriorityMonitor(Priority, new FakeECoreCpuInfo(), time);
        var desktopPins = new DesktopPinService(
            DesktopShell, new DesktopPinRecordStore(_stateDirectory), () => (0, string.Empty), () => [], time);
        var rules = new RulesFeature(priorityMonitor, desktopPins, Foreground, dispatcher);

        var executor = new HotkeyCommandExecutor(Executed);
        var hotkeys = new HotkeyService(
            HotkeyKeyboard, dispatcher, executor, new CommandSequenceRunner(executor, time, dispatcher.Post),
            new HotkeyRecordingCommands(Executed), new HotkeyWindowFinder(Executed));

        var startupApps = new StartupAppService(Launcher, Placer, new FakeStartupDisplayInfo(), time);

        Backup = new PowerModeBackup(_stateDirectory, time);
        Host = new FeatureHost(dispatcher, Store, Guard, new FeatureHostServices(
            overlays, rules, hotkeys, Power, Backup, PowerToggle, indicator, priorityMonitor, Priority, startupApps));
    }

    public CallLog Log { get; } = new();

    public ManualTimeProvider Time { get; } = new();

    public FakeStartupAppLauncher Launcher { get; } = new();

    public FakeAppWindowPlacer Placer { get; } = new();

    public List<string> Executed { get; } = [];

    public FakeFeatureSettingsStore Store { get; } = new();

    public FakeKurokoGuard Guard { get; } = new();

    public FakeKeyboardHook Keyboard { get; } = new();

    public HotkeyKeyboardHook HotkeyKeyboard { get; } = new();

    public FakeMouseTracker Mouse { get; } = new();

    public FakeForegroundWatcher Foreground { get; } = new();

    public FakeDesktopPinShell DesktopShell { get; } = new();

    public FakeProcessPriorityService Priority { get; } = new();

    public FakePowerModeService Power { get; }

    public FakePowerToggleListener PowerToggle { get; } = new();

    public PowerModeBackup Backup { get; }

    public ProcessPriorityMonitor PriorityMonitor { get; }

    public FakeBackgroundImageWindow Background { get; }

    public FeatureHost Host { get; }
    public void Dispose()
    {
        if (Directory.Exists(_stateDirectory))
        {
            Directory.Delete(_stateDirectory, recursive: true);
        }
    }
}

internal sealed class FakePowerToggleListener : IPowerToggleListener
{
    public Action? Signaled { get; private set; }

    public bool Disposed { get; private set; }

    public void Start(Action onSignaled) => Signaled = onSignaled;

    public void Dispose() => Disposed = true;
}

internal sealed class FakeMouseTracker : IMouseTracker
{
    public event Action<int, int>? PositionChanged;

    public bool IsRunning { get; private set; }

    public void Start(int intervalMs = 16) => IsRunning = true;

    public void StopTracking() => IsRunning = false;

    public void Move(int x, int y) => PositionChanged?.Invoke(x, y);

    public void Dispose() => StopTracking();
}
