using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Input;
using WindowsMetrics.Services.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys.Services;

public sealed class HotkeyTableTests
{
    private readonly HotkeyTable _table = new();

    [Fact]
    public void Find_DuplicateCombination_ReturnsFirst()
    {
        var first = new HotkeyEntry { Vkey = 'A', Modifiers = 2, Disable = true };
        _table.Load([first, new HotkeyEntry { Vkey = 'A', Modifiers = 2 }]);

        Assert.Same(first, _table.Find(new HotkeyPress('A', 2)));
    }

    [Fact]
    public void Find_DifferentModifiersOrUnassignedKey_ReturnsNull()
    {
        _table.Load([new HotkeyEntry { Vkey = 'A', Modifiers = 2 }, new HotkeyEntry()]);

        Assert.Null(_table.Find(new HotkeyPress('A', 6)));
        Assert.Null(_table.Find(new HotkeyPress(0, 0)));
    }

    [Fact]
    public void Load_DropsEntriesFromThe257th()
    {
        _table.Load([.. Enumerable.Range(1, 257).Select(vkey => new HotkeyEntry { Vkey = vkey })]);

        Assert.Equal(256, _table.Entries.Count);
        Assert.NotNull(_table.Find(new HotkeyPress(256, 0)));
        Assert.Null(_table.Find(new HotkeyPress(257, 0)));
    }

    [Fact]
    public void Clear_RemovesAll()
    {
        _table.Load([new HotkeyEntry { Vkey = 'A' }]);

        _table.Clear();

        Assert.Empty(_table.Entries);
    }
}
