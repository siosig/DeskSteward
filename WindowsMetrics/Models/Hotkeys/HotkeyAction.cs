namespace WindowsMetrics.Models.Hotkeys;

/// <summary>The kind of action a hotkey entry performs.</summary>
public closed record HotkeyAction
{
    /// <summary>Determines the action from the entry. <c>Disable</c> and <c>AutoStart</c> are checked by the caller.</summary>
    public static HotkeyAction Resolve(HotkeyEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (entry.Exe.Length > 0)
        {
            return new LaunchAction(entry.Exe, entry.Args, entry.Dir, entry.Admin, entry.CmdShow, entry.MultInst);
        }

        if (entry.Cmd is not ((>= 0 and <= 120) or (>= 200 and <= 299)))
        {
            return new NoHotkeyAction();
        }

        IReadOnlyList<HotkeyCommand> commands = entry.GetCommands();
        return commands.Count == 1
            ? new CommandAction(entry.Cmd, entry.Args)
            : new SequenceAction([.. commands.Select(command => new CommandAction(command.Cmd, command.Args))], entry.Sequence!.IntervalMs);
    }
}

/// <summary>There is nothing to execute.</summary>
public sealed record NoHotkeyAction : HotkeyAction;

/// <summary>Execution of an internal command.</summary>
public sealed record CommandAction(int Id, string Args) : HotkeyAction;

/// <summary>Sequential execution of internal commands. <paramref name="Steps"/> has two or more.</summary>
public sealed record SequenceAction(IReadOnlyList<CommandAction> Steps, int IntervalMs) : HotkeyAction
{
    /// <summary>Whether the command sequence and interval are the same.</summary>
    public bool HasSameContent(SequenceAction other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return IntervalMs == other.IntervalMs && Steps.SequenceEqual(other.Steps);
    }
}

/// <summary>Launch of an exe / URL / folder.</summary>
public sealed record LaunchAction(string Exe, string Args, string Dir, bool AsAdmin, int CmdShow, bool AllowMultiple) : HotkeyAction;
