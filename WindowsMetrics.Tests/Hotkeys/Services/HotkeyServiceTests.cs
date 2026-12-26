using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Hotkeys.Services;

public sealed class HotkeyServiceTests
{
    private readonly List<string> _log = [];
    private readonly HotkeyKeyboardHook _hook = new();
    private readonly HotkeyWindowFinder _windows;
    private readonly ManualTimeProvider _time = new();

    public HotkeyServiceTests() => _windows = new HotkeyWindowFinder(_log);

    private HotkeyService CreateService()
    {
        var executor = new HotkeyCommandExecutor(_log);
        var sequences = new CommandSequenceRunner(executor, _time, action => action());
        return new(_hook, new InlineDispatcher(), executor, sequences, new HotkeyRecordingCommands(_log), _windows);
    }

    private static HotkeySettings Settings(params HotkeyEntry[] entries) => new() { Hotkeys = [.. entries] };

    private static HotkeySettings Settings(HookMode mode) => new() { GlobalOptions = new() { HookMode = mode } };

    private static HotkeyEntry Sequence(bool autoStart = false, bool disable = false)
    {
        var entry = new HotkeyEntry { Vkey = 'S', Modifiers = 2, AutoStart = autoStart, Disable = disable };
        entry.SetCommands([new HotkeyCommand { Cmd = 117 }, new HotkeyCommand { Cmd = 2 }], 100);
        return entry;
    }

    private static HotkeyEntry Launch(bool multInst = false, bool autoStart = false, bool disable = false) => new()
    {
        Exe = "app.exe",
        Args = "-a",
        Dir = @"C:\work",
        MultInst = multInst,
        AutoStart = autoStart,
        Disable = disable,
    };

    private void Elapse() => _time.Advance(TimeSpan.FromMilliseconds(100));

    [Fact]
    public void StartThenStop_AcquiresAndReleasesHook()
    {
        HotkeyService service = CreateService();

        Assert.True(service.Start(Settings(new HotkeyEntry { Vkey = 'B', Cmd = 201 })));
        Assert.True(service.IsRunning);
        Assert.Single(service.Entries);
        Assert.Equal(1, _hook.LeaseCount);

        service.Stop();

        Assert.False(service.IsRunning);
        Assert.Empty(service.Entries);
        Assert.Equal(0, _hook.LeaseCount);
        Assert.False(_hook.HasKeyDownCallback);
    }

    [Fact]
    public void Start_Twice_AcquiresOnce()
    {
        HotkeyService service = CreateService();
        service.Start(new HotkeySettings());

        Assert.True(service.Start(new HotkeySettings()));
        Assert.Equal(1, _hook.LeaseCount);
    }

    [Fact]
    public void Start_HookModeNone_RunsWithoutHook()
    {
        HotkeyService service = CreateService();

        Assert.True(service.Start(Settings(HookMode.None)));
        Assert.True(service.IsRunning);
        Assert.Equal(0, _hook.AcquireCount);
    }

    [Fact]
    public void Start_WhenHookFails_ReturnsFalse()
    {
        _hook.AcquireSucceeds = false;
        HotkeyService service = CreateService();

        Assert.False(service.Start(new HotkeySettings()));
        Assert.False(service.IsRunning);
    }

    [Fact]
    public void Reload_ReplacesEntries_AndKeepsHook()
    {
        HotkeyService service = CreateService();
        service.Start(Settings(new HotkeyEntry { Vkey = 'C', Cmd = 202 }));

        service.Reload(Settings(new HotkeyEntry { Vkey = 'D', Cmd = 203 }, new HotkeyEntry { Vkey = 'E', Cmd = 210 }));

        Assert.Equal(2, service.Entries.Count);
        Assert.Equal(1, _hook.AcquireCount);
        Assert.True(service.IsRunning);
    }

    [Fact]
    public void Reload_HookModeChanged_ReinstallsHook()
    {
        HotkeyService service = CreateService();
        service.Start(new HotkeySettings());

        service.Reload(Settings(HookMode.LowLevel));
        Assert.Equal(2, _hook.AcquireCount);
        Assert.Equal(1, _hook.LeaseCount);

        service.Reload(Settings(HookMode.None));
        Assert.Equal(0, _hook.LeaseCount);
        Assert.True(service.IsRunning);
    }

    [Fact]
    public void Reload_WhileNotRunning_DoesNothing()
    {
        HotkeyService service = CreateService();

        service.Reload(Settings(new HotkeyEntry { Vkey = 'C', Cmd = 202 }));

        Assert.False(service.IsRunning);
        Assert.Empty(service.Entries);
        Assert.Equal(0, _hook.AcquireCount);
    }

    [Fact]
    public void Execute_ExistingWindow_BringsToFrontWithoutLaunching()
    {
        _windows.ExistingWindow = 7;

        CreateService().Execute(Launch());

        Assert.Equal(["Windows.Find(app.exe)", "Windows.BringToFront(7)"], _log);
    }

    [Fact]
    public void Execute_BringToFrontFails_Launches()
    {
        _windows.ExistingWindow = 7;
        _windows.BringToFrontResult = false;

        CreateService().Execute(Launch());

        Assert.Equal(
            ["Windows.Find(app.exe)", "Windows.BringToFront(7)", @"Process.Launch(app.exe|-a|C:\work|False|0)"],
            _log);
    }

    [Fact]
    public void Execute_MultiInstance_LaunchesWithoutSearching()
    {
        _windows.ExistingWindow = 7;

        CreateService().Execute(Launch(multInst: true));

        Assert.Equal([@"Process.Launch(app.exe|-a|C:\work|False|0)"], _log);
    }

    [Fact]
    public void Execute_Disabled_DoesNothing()
    {
        HotkeyService service = CreateService();

        service.Execute(Launch(disable: true));
        service.Execute(Sequence(disable: true));
        Elapse();

        Assert.Empty(_log);
    }

    [Fact]
    public void RunAutoStartEntries_LaunchesWithoutForegrounding()
    {
        _windows.ExistingWindow = 7;
        HotkeyService service = CreateService();
        service.Start(Settings(
            Launch(autoStart: true),
            Launch(autoStart: true, disable: true),
            new HotkeyEntry { Cmd = 201, AutoStart = true },
            new HotkeyEntry { Cmd = 202 }));
        Assert.Empty(_log);

        service.RunAutoStartEntries();

        Assert.Equal([@"Process.Launch(app.exe|-a|C:\work|False|0)", "Executor.Execute(201,)"], _log);
    }

    [Fact]
    public void RunAutoStartEntries_Sequence_RunsAllSteps()
    {
        HotkeyService service = CreateService();
        service.Start(Settings(Sequence(autoStart: true)));

        service.RunAutoStartEntries();
        Elapse();

        Assert.Equal(["Executor.Execute(117,)", "Executor.Execute(2,)"], _log);
    }

    [Fact]
    public void Reload_DuringSequence_KeepsRunning()
    {
        HotkeyService service = CreateService();
        service.Start(new HotkeySettings());
        service.Execute(Sequence());

        service.Reload(new HotkeySettings());
        Elapse();

        Assert.Equal(2, _log.Count);
    }

    [Fact]
    public void Stop_DuringSequence_CancelsRemaining()
    {
        HotkeyService service = CreateService();
        service.Start(new HotkeySettings());
        service.Execute(Sequence());

        service.Stop();
        Elapse();

        Assert.Single(_log);
    }

    [Fact]
    public void Stop_AfterFailedReload_CancelsRemaining()
    {
        HotkeyService service = CreateService();
        service.Start(new HotkeySettings());
        service.Execute(Sequence());
        _hook.AcquireSucceeds = false;
        service.Reload(Settings(HookMode.LowLevel));
        Assert.False(service.IsRunning);

        service.Stop();
        Elapse();

        Assert.Single(_log);
    }
}
