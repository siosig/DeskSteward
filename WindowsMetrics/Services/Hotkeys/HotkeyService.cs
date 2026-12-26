using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Input;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Abstractions.Hotkeys;
using WindowsMetrics.Services.Abstractions.Input;
using WindowsMetrics.Services.Abstractions.Windows;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Hotkeys;

using ICommandExecutor = WindowsMetrics.Services.Abstractions.Hotkeys.ICommandExecutor;

/// <summary>キーの検出、照合、実行をつなぐ。公開メンバは機能スレッドから呼ぶ。</summary>
public sealed class HotkeyService(
    IKeyboardHook keyboard,
    IFeatureDispatcher dispatcher,
    ICommandExecutor executor,
    CommandSequenceRunner sequences,
    IProcessCommands processes,
    IWindowFinder windows)
{
    private readonly HotkeyTable _table = new();
    private IDisposable? _lease;
    private HookMode _mode;

    /// <summary>動作中か。</summary>
    public bool IsRunning { get; private set; }

    /// <summary>読み込んだ項目。</summary>
    public IReadOnlyList<HotkeyEntry> Entries => _table.Entries;

    /// <summary>項目を読み込み、必要ならフックを入れる。</summary>
    public bool Start(HotkeySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (IsRunning)
        {
            FeatureLog.Hotkey.Warning("HotkeyService.Start called while already running");
            return true;
        }

        _mode = settings.GlobalOptions.HookMode;
        if (!TryHook())
        {
            return false;
        }

        _table.Load(settings.Hotkeys);
        IsRunning = true;
        FeatureLog.Hotkey.Information("HotkeyService started: hotkeys={Count}, mode={Mode}", Entries.Count, _mode);
        return true;
    }

    /// <summary>項目を入れ替える。フックの方式が変わったら入れ直す。実行中の連続コマンドは止めない。</summary>
    public void Reload(HotkeySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!IsRunning)
        {
            FeatureLog.Hotkey.Warning("HotkeyService.Reload called while not running");
            return;
        }

        _table.Load(settings.Hotkeys);
        HookMode mode = settings.GlobalOptions.HookMode;
        if (mode != _mode)
        {
            _mode = mode;
            Unhook();
            IsRunning = TryHook();
        }

        FeatureLog.Hotkey.Information("HotkeyService reloaded: hotkeys={Count}", Entries.Count);
    }

    /// <summary>連続コマンドを中止し、フックを返して項目を空にする。</summary>
    public void Stop()
    {
        // Sequences may remain even when the service is not running (failed reload, direct execution).
        sequences.CancelAll();
        Unhook();
        _table.Clear();
        IsRunning = false;
    }

    /// <summary>自動実行の項目を順に実行する。</summary>
    public void RunAutoStartEntries()
    {
        foreach (HotkeyEntry entry in Entries)
        {
            if (entry.AutoStart)
            {
                // Automatic execution always starts a new process.
                Run(entry, reuseWindow: false);
            }
        }
    }

    /// <summary>項目を実行する。無効な項目は何もしない。</summary>
    public void Execute(HotkeyEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Run(entry, reuseWindow: true);
    }

    private void Run(HotkeyEntry entry, bool reuseWindow)
    {
        if (entry.Disable)
        {
            return;
        }

        FeatureLog.Hotkey.Information("executing hotkey entry: cmd={Cmd} exe={Exe}", entry.Cmd, entry.Exe);
        switch (HotkeyAction.Resolve(entry))
        {
            case CommandAction command:
                RunCommand(command);
                break;
            case SequenceAction sequence:
                sequences.Start(sequence);
                break;
            case LaunchAction launch:
                Launch(launch, reuseWindow);
                break;
        }
    }

    private void RunCommand(CommandAction command)
    {
        if (executor.Execute(command.Id, command.Args) is { } error)
        {
            FeatureLog.Hotkey.Warning("command execution failed: cmd={Cmd} err={Error}", command.Id, error);
        }
    }

    private void Launch(LaunchAction launch, bool reuseWindow)
    {
        if (reuseWindow && !launch.AllowMultiple)
        {
            nint existing = windows.FindWindowByExeName(launch.Exe);
            if (existing != 0 && windows.BringWindowToFront(existing))
            {
                return;
            }
        }

        CommandError? error = processes.LaunchApp(launch.Exe, launch.Args, launch.Dir, launch.AsAdmin, launch.CmdShow);
        if (error is not null)
        {
            FeatureLog.Hotkey.Warning("LaunchApp failed: exe={Exe} err={Error}", launch.Exe, error);
        }
    }

    private bool TryHook()
    {
        if (_mode == HookMode.None)
        {
            return true;
        }

        _lease = keyboard.Acquire();
        if (_lease is null)
        {
            FeatureLog.Hotkey.Warning("keyboard hook could not be installed");
            return false;
        }

        // The callback runs on the hook thread, so matching and execution move to the feature thread.
        keyboard.SetKeyDownCallback(press => dispatcher.Post(() => OnKeyDown(press)));
        return true;
    }

    private void Unhook()
    {
        if (_lease is null)
        {
            return;
        }

        keyboard.SetKeyDownCallback(null);
        _lease.Dispose();
        _lease = null;
    }

    private void OnKeyDown(HotkeyPress press)
    {
        // A press posted before Stop finds an empty table.
        if (_table.Find(press) is { } entry)
        {
            Execute(entry);
        }
    }
}
