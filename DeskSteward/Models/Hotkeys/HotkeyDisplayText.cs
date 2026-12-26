using System.Text;
using System.Globalization;
using DeskSteward.Models.Localization;
using DeskSteward.Models.Input;

namespace DeskSteward.Models.Hotkeys;

/// <summary>Builds the strings shown on the hotkey settings list and edit screens.</summary>
public static class HotkeyDisplayText
{
    // Pseudo key numbers that represent mouse operations.
    private const int VkMouse = 512;

    private static readonly CompositeFormat HotkeyTextStepWithArgumentsFormat = CompositeFormat.Parse(UiStrings.HotkeyText_StepWithArguments);
    private static readonly CompositeFormat HotkeyTextSequenceFormat = CompositeFormat.Parse(UiStrings.HotkeyText_Sequence);

    /// <summary>Display of the modifier keys and the key joined together (e.g. <c>Ctrl+Alt+A</c>).</summary>
    public static string DescribeHotkey(HotkeyEntry entry) =>
        ModifiersToString(entry.Modifiers) + VkeyToString(entry.Vkey);

    /// <summary>File name of the launch target, or display name of the internal command.</summary>
    public static string DescribeAction(HotkeyEntry entry)
    {
        if (!string.IsNullOrEmpty(entry.Exe))
        {
            int p = entry.Exe.LastIndexOfAny(['\\', '/']);
            return p < 0 ? entry.Exe : entry.Exe[(p + 1)..];
        }

        if (entry.Cmd < 0)
        {
            return UiStrings.HotkeyText_NotSet;
        }

        IReadOnlyList<HotkeyCommand> commands = entry.GetCommands();
        return commands.Count == 1 ? CommandCatalog.LabelFor(entry.Cmd) : DescribeSequence(commands);
    }

    /// <summary>One line shown in the list on the edit screen (e.g. <c>1. Text: Paste text (arguments: abc)</c>).</summary>
    public static string DescribeStep(int number, HotkeyCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        string text = $"{number}. {CommandCatalog.LabelFor(command.Cmd)}";
        return string.IsNullOrEmpty(command.Args) ? text : string.Format(CultureInfo.CurrentCulture, HotkeyTextStepWithArgumentsFormat, text, command.Args);
    }

    private static string DescribeSequence(IReadOnlyList<HotkeyCommand> commands)
    {
        List<string> groups = [];
        int start = 0;
        for (int i = 1; i <= commands.Count; i++)
        {
            if (i < commands.Count && commands[i].Cmd == commands[start].Cmd)
            {
                continue;
            }

            string label = CommandCatalog.LabelFor(commands[start].Cmd);
            groups.Add(i - start == 1 ? label : $"{label} ×{i - start}");
            start = i;
        }

        return string.Format(CultureInfo.CurrentCulture, HotkeyTextSequenceFormat, commands.Count, string.Join(" → ", groups));
    }

    /// <summary>Converts the <c>ModifierFlags</c> bit set into a string in the order <c>Ctrl+Alt+Shift+Win+</c>.</summary>
    public static string ModifiersToString(int modifiers)
    {
        string s = string.Empty;
        if ((modifiers & ModifierFlags.Control) != 0)
        {
            s += "Ctrl+";
        }

        if ((modifiers & ModifierFlags.Alt) != 0)
        {
            s += "Alt+";
        }

        if ((modifiers & ModifierFlags.Shift) != 0)
        {
            s += "Shift+";
        }

        if ((modifiers & ModifierFlags.Win) != 0)
        {
            s += "Win+";
        }

        return s;
    }

    /// <summary>Converts a virtual key code into a human-readable form.</summary>
    public static string VkeyToString(int vkey)
    {
        if (vkey == 0)
        {
            return UiStrings.HotkeyText_NotSet;
        }

        if (vkey is >= 'A' and <= 'Z' or >= '0' and <= '9')
        {
            return ((char)vkey).ToString();
        }

        if (vkey is >= VirtualKeys.F1 and <= VirtualKeys.F24)
        {
            return $"F{vkey - VirtualKeys.F1 + 1}";
        }

        return vkey switch
        {
            VirtualKeys.Return => "Enter",
            VirtualKeys.Escape => "Esc",
            VirtualKeys.Tab => "Tab",
            VirtualKeys.Back => "Backspace",
            VirtualKeys.Delete => "Delete",
            VirtualKeys.Insert => "Insert",
            VirtualKeys.Home => "Home",
            VirtualKeys.End => "End",
            VirtualKeys.Prior => "PgUp",
            VirtualKeys.Next => "PgDn",
            VirtualKeys.Up => "↑",
            VirtualKeys.Down => "↓",
            VirtualKeys.Left => "←",
            VirtualKeys.Right => "→",
            VirtualKeys.Space => "Space",
            VirtualKeys.Snapshot => "PrintScreen",
            VirtualKeys.Pause => "Pause",
            VirtualKeys.CapsLock => "CapsLock",
            VirtualKeys.NumLock => "NumLock",
            VirtualKeys.Scroll => "ScrollLock",
            VkMouse => UiStrings.HotkeyText_Mouse,
            _ => $"VK_0x{vkey:X}",
        };
    }
}
