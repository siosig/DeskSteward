using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys;

public sealed class CommandStepListTests
{
    private static HotkeyCommand Command(int cmd) => new() { Cmd = cmd, Args = $"a{cmd}" };

    private static CommandStepList Create(params int[] ids) => new([.. ids.Select(Command)]);

    private static int[] Ids(CommandStepList list) => [.. list.Items.Select(c => c.Cmd)];

    [Fact]
    public void Constructor_Empty_Throws() =>
        Assert.Throws<ArgumentException>(() => new CommandStepList([]));

    [Fact]
    public void Constructor_CopiesInputAndSelectsFirst()
    {
        List<HotkeyCommand> source = [Command(1), Command(2)];
        CommandStepList list = new(source);

        source[0].Args = "changed";
        source.Add(Command(3));

        Assert.Equal([1, 2], Ids(list));
        Assert.Equal("a1", list.Items[0].Args);
        Assert.Equal(0, list.SelectedIndex);
        Assert.Same(list.Items[0], list.Selected);
    }

    [Fact]
    public void AddCopy_InsertsAfterSelectedAndSelectsCopy()
    {
        CommandStepList list = Create(1, 2);

        list.AddCopy();

        Assert.Equal([1, 1, 2], Ids(list));
        Assert.Equal(1, list.SelectedIndex);
        Assert.Equal(list.Items[0], list.Items[1]);
        Assert.NotSame(list.Items[0], list.Items[1]);
    }

    [Fact]
    public void AddCopy_AtMaximum_DoesNothing()
    {
        CommandStepList list = Create([.. Enumerable.Range(0, CommandSequence.MaxCommands - 1)]);
        Assert.True(list.CanAdd);

        list.AddCopy();
        Assert.False(list.CanAdd);
        list.Select(10);
        list.AddCopy();

        Assert.Equal(CommandSequence.MaxCommands, list.Items.Count);
        Assert.Equal(10, list.SelectedIndex);
    }

    [Fact]
    public void RemoveSelected_SingleItem_DoesNothing()
    {
        CommandStepList list = Create(1);

        Assert.False(list.CanRemove);
        list.RemoveSelected();

        Assert.Equal([1], Ids(list));
        Assert.Equal(0, list.SelectedIndex);
    }

    [Theory]
    [InlineData(0, new[] { 2, 3 }, 0)]
    [InlineData(1, new[] { 1, 3 }, 1)]
    [InlineData(2, new[] { 1, 2 }, 1)]
    public void RemoveSelected_KeepsPositionOrSelectsPrevious(int index, int[] expected, int selected)
    {
        CommandStepList list = Create(1, 2, 3);
        list.Select(index);

        Assert.True(list.CanRemove);
        list.RemoveSelected();

        Assert.Equal(expected, Ids(list));
        Assert.Equal(selected, list.SelectedIndex);
    }

    [Fact]
    public void Move_CarriesSelection()
    {
        CommandStepList list = Create(1, 2, 3);
        list.Select(1);

        list.MoveUp();
        Assert.Equal([2, 1, 3], Ids(list));
        Assert.Equal(0, list.SelectedIndex);

        list.MoveDown();
        list.MoveDown();
        Assert.Equal([1, 3, 2], Ids(list));
        Assert.Equal(2, list.SelectedIndex);
    }

    [Fact]
    public void Move_AtEdge_DoesNothing()
    {
        CommandStepList list = Create(1, 2);

        Assert.False(list.CanMoveUp);
        Assert.True(list.CanMoveDown);
        list.MoveUp();
        Assert.Equal([1, 2], Ids(list));
        Assert.Equal(0, list.SelectedIndex);

        list.Select(1);
        Assert.True(list.CanMoveUp);
        Assert.False(list.CanMoveDown);
        list.MoveDown();
        Assert.Equal([1, 2], Ids(list));
        Assert.Equal(1, list.SelectedIndex);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Select_OutOfRange_IsIgnored(int index)
    {
        CommandStepList list = Create(1, 2);
        list.Select(1);

        list.Select(index);

        Assert.Equal(1, list.SelectedIndex);
    }

    [Fact]
    public void ReplaceSelected_ReplacesOnlySelected()
    {
        CommandStepList list = Create(1, 2);
        list.Select(1);

        list.ReplaceSelected(Command(9));

        Assert.Equal([1, 9], Ids(list));
        Assert.Equal(1, list.SelectedIndex);
        Assert.Equal(Command(9), list.Selected);
    }
}
