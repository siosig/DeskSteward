using DeskSteward.Models.Hotkeys;
using DeskSteward.Models.Input;
using DeskSteward.Services.Abstractions.Features;
using DeskSteward.Services.Abstractions.Hotkeys;
using DeskSteward.Services.Abstractions.Input;
using DeskSteward.Services.Abstractions.Windows;
using DeskSteward.Services.Diagnostics;

namespace DeskSteward.Services.Hotkeys;

using ICommandExecutor = DeskSteward.Services.Abstractions.Hotkeys.ICommandExecutor;

/// <summary>Connects key detection, matching, and execution. Public members are called from the feature thread.</summary>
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

    /// <summary>Whether it is running.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>The loaded items.</summary>
    public IReadOnlyList<HotkeyEntry> Entries => _table.Entries;

    /// <summary>Loads the items and installs the hook if needed.</summary>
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

    /// <summary>Replaces the items. Reinstalls the hook if the hook method changes. Running command sequences are not stopped.</summary>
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

    /// <summary>Cancels command sequences, releases the hook, and empties the items.</summary>
    public void Stop()
    {
        // Sequences may remain even when the service is not running (failed reload, direct execution).
        sequences.CancelAll();
        Unhook();
        _table.Clear();
        IsRunning = false;
    }

    /// <summary>Runs the auto-run items in order.</summary>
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

    /// <summary>Runs an item. Does nothing for a disabled item.</summary>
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
