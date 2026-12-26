namespace WindowsMetrics.Models.Hotkeys;

/// <summary>The sequence of commands being edited and the selected position. Always has at least one.</summary>
public sealed class CommandStepList
{
    private readonly List<HotkeyCommand> _items;

    public CommandStepList(IReadOnlyList<HotkeyCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        if (commands.Count == 0)
        {
            throw new ArgumentException("At least one command is required.", nameof(commands));
        }

        _items = [.. commands.Select(command => command with { })];
    }

    public IReadOnlyList<HotkeyCommand> Items => _items;

    public int SelectedIndex { get; private set; }

    public HotkeyCommand Selected => _items[SelectedIndex];

    public bool CanAdd => _items.Count < CommandSequence.MaxCommands;

    public bool CanRemove => _items.Count > 1;

    public bool CanMoveUp => SelectedIndex > 0;

    public bool CanMoveDown => SelectedIndex < _items.Count - 1;

    /// <summary>Out-of-range values are ignored.</summary>
    public void Select(int index)
    {
        if (index >= 0 && index < _items.Count)
        {
            SelectedIndex = index;
        }
    }

    /// <summary>Duplicates the selected command, inserts it right after, and selects the inserted one.</summary>
    public void AddCopy()
    {
        if (!CanAdd)
        {
            return;
        }

        _items.Insert(SelectedIndex + 1, Selected with { });
        SelectedIndex++;
    }

    /// <summary>Removes the selected command and selects the same position (the previous one if it was last).</summary>
    public void RemoveSelected()
    {
        if (!CanRemove)
        {
            return;
        }

        _items.RemoveAt(SelectedIndex);
        SelectedIndex = Math.Min(SelectedIndex, _items.Count - 1);
    }

    public void MoveUp()
    {
        if (CanMoveUp)
        {
            SwapSelected(SelectedIndex - 1);
        }
    }

    public void MoveDown()
    {
        if (CanMoveDown)
        {
            SwapSelected(SelectedIndex + 1);
        }
    }

    /// <summary>Replaces the selected command.</summary>
    public void ReplaceSelected(HotkeyCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _items[SelectedIndex] = command;
    }

    private void SwapSelected(int target)
    {
        (_items[target], _items[SelectedIndex]) = (_items[SelectedIndex], _items[target]);
        SelectedIndex = target;
    }
}
