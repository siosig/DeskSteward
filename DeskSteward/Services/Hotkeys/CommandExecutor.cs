using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;
using DeskSteward.Services.Diagnostics;

namespace DeskSteward.Services.Hotkeys;

using ICommandExecutor = DeskSteward.Services.Abstractions.Hotkeys.ICommandExecutor;

/// <summary>Dispatches internal command IDs (0-120 and 200-299) to their targets.</summary>
public sealed class CommandExecutor(CommandSet commands, AppCommands appCommands) : ICommandExecutor
{
    private const int DefaultOpacity = 128;

    /// <summary>Whether the ID is within the command ID range.</summary>
    public static bool IsValidCommandId(int id) => id is >= 0 and <= 120 or >= 200 and <= 299;

    /// <summary>Executes an internal command. Null on success. Exceptions are not propagated.</summary>
    public CommandError? Execute(int id, string args)
    {
        try
        {
            return ExecuteCore(id, args ?? string.Empty);
        }
        catch (Exception ex)
        {
            // The caller is the hotkey dispatch of a resident process, which must not be brought down.
            FeatureLog.Command.Error(ex, "command threw: id={Id}", id);
            return CommandError.ApiCallFailed;
        }
    }

    private CommandError? ExecuteCore(int id, string args)
    {
        if (!IsValidCommandId(id))
        {
            FeatureLog.Command.Warning("command ID out of range: {Id}", id);
            return CommandError.InvalidCommand;
        }

        if (id is >= 230 and <= 235)
        {
            return commands.WindowShortcut.Execute(id);
        }

        if (id is >= 236 and <= 239)
        {
            return commands.VirtualDesktop.MoveForegroundWindow(id);
        }

        if (AppCommands.IsAppCommandId(id))
        {
            return appCommands.Execute(id, args);
        }

        if (ScreenEdgeLayout.FromCommandId(id) is { } edge)
        {
            return commands.Window.SnapToRegion(edge);
        }

        return id switch
        {
            // Volume
            13 or 15 => commands.Volume.AdjustVolume(0.05f),
            14 or 16 => commands.Volume.AdjustVolume(-0.05f),
            17 or 58 => commands.Volume.ToggleMute(),
            78 => commands.Volume.ExecuteVolumeCommand(args),

            // Power
            2 or 38 => commands.Power.Shutdown(),
            3 => commands.Power.Restart(),
            4 => commands.Power.Sleep(),
            5 => commands.Power.LogOff(),
            19 => commands.Power.TurnOffMonitor(),
            63 => commands.Power.LockWorkstation(),
            64 => commands.Power.Hibernate(),

            // Window
            7 => commands.Window.MaximizeActiveWindow(),
            8 or 101 => commands.Window.MinimizeActiveWindow(),
            9 => commands.Window.CloseActiveWindow(),
            10 or 25 => commands.Window.ToggleAlwaysOnTop(),
            28 or 90 => commands.Window.CenterWindow(),
            65 or 102 or 115 => null, // no action
            77 => commands.Window.SetOpacity(ParseOpacity(args)),
            81 => commands.Window.ShowDesktop(),
            83 or 84 => commands.Window.SwitchToNextWindow(),
            110 => commands.Window.AdjustForegroundOpacityBy(10),
            111 => commands.Window.AdjustForegroundOpacityBy(-10),
            112 => commands.Window.MaximizeAll(),

            // Mouse
            37 or 43 or 44 or 45 or 75 or 76 or 79 or 80 or 108 => commands.Mouse.Execute(id),

            // Media
            0 or 100 => commands.Media.EjectCD(args),
            1 => commands.Media.CloseCD(args),
            39 => commands.Media.PlayPauseCd(),
            40 => commands.Media.NextTrack(),
            41 => commands.Media.StopMedia(),
            42 => commands.Media.PrevTrack(),
            120 => commands.Media.PlayPause(),

            // Text and macros
            26 or 27 or 74 => commands.Text.ExecuteMacro(args),
            67 => commands.Text.PasteText(args),
            94 => commands.Text.SetClipboardText(args),

            // Process
            11 => commands.Process.KillForegroundProcess(),
            20 or 60 => commands.Process.LaunchApp(args, string.Empty, string.Empty, asAdmin: false),
            59 => commands.Process.LaunchApp(args, string.Empty, string.Empty, asAdmin: true),
            >= 46 and <= 49 => commands.Process.SetForegroundProcessPriority(CommandArguments.PriorityClassFor(id)),

            // Display
            18 => commands.Display.RotateDisplay(90),
            23 => commands.Display.RotateDisplay(180),

            // System
            6 or 12 or 22 or 24 or (>= 50 and <= 57) or 61 or 66 or 70 or (>= 85 and <= 89) or 91
                or (>= 95 and <= 99) or (>= 103 and <= 107) or 109 or 113 or 114 => commands.System.Execute(id, args),

            // Virtual desktop
            116 => commands.VirtualDesktop.SwitchNext(),
            117 => commands.VirtualDesktop.SwitchPrevious(),
            118 => commands.VirtualDesktop.CreateNew(),
            119 => commands.VirtualDesktop.CloseCurrent(),

            _ => Unassigned(id),
        };
    }

    private static CommandError? Unassigned(int id)
    {
        FeatureLog.Command.Warning("command ID has no action: {Id}", id);
        return CommandError.InvalidCommand;
    }

    private static int ParseOpacity(string args) =>
        CommandArguments.TryReadLeadingInt(args, out int value) ? value : DefaultOpacity;
}
