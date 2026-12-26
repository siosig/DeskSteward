using DeskSteward.Models.Hotkeys;
using DeskSteward.Models.Input;

namespace DeskSteward.Services.Hotkeys;

/// <summary>Holds the registered hotkeys and matches them against pressed keys.</summary>
public sealed class HotkeyTable
{
    private const int MaxEntries = 256;

    /// <summary>The loaded items.</summary>
    public IReadOnlyList<HotkeyEntry> Entries { get; private set; } = [];

    /// <summary>Replaces the contents with the first 256 entries.</summary>
    public void Load(IReadOnlyList<HotkeyEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Entries = [.. entries.Take(MaxEntries)];
    }

    /// <summary>Discards all items.</summary>
    public void Clear() => Entries = [];

    /// <summary>Returns the first item whose virtual key and modifier keys match exactly.</summary>
    public HotkeyEntry? Find(HotkeyPress press)
    {
        foreach (HotkeyEntry entry in Entries)
        {
            // A vkey of 0 means that no key is assigned.
            if (entry.Vkey != 0 && entry.Vkey == press.VirtualKey && entry.Modifiers == press.Modifiers)
            {
                return entry;
            }
        }

        return null;
    }
}
