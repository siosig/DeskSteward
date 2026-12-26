using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys;

public class HotkeyActionTests
{
    [Fact]
    public void Resolve_CommandEntry_ReturnsCommandAction()
    {
        var entry = new HotkeyEntry { Cmd = 200, Args = "a" };

        Assert.Equal(new CommandAction(200, "a"), HotkeyAction.Resolve(entry));
    }

    [Fact]
    public void Resolve_EntryWithExe_ReturnsLaunchAction()
    {
        var entry = new HotkeyEntry
        {
            Exe = "notepad.exe",
            Args = "a.txt",
            Dir = @"C:\work",
            Admin = true,
            CmdShow = 3,
            MultInst = true,
            Cmd = 200,
        };

        Assert.Equal(new LaunchAction("notepad.exe", "a.txt", @"C:\work", true, 3, true), HotkeyAction.Resolve(entry));
    }

    [Fact]
    public void Resolve_EntryWithoutCommandOrExe_ReturnsNoHotkeyAction()
    {
        var entry = new HotkeyEntry { Cmd = -1 };

        Assert.Equal(new NoHotkeyAction(), HotkeyAction.Resolve(entry));
    }

    [Fact]
    public void Resolve_MultipleCommands_ReturnsSequenceAction()
    {
        var entry = new HotkeyEntry();
        entry.SetCommands([new HotkeyCommand { Cmd = 117 }, new HotkeyCommand { Cmd = 2 }], 250);

        SequenceAction sequence = Assert.IsType<SequenceAction>(HotkeyAction.Resolve(entry));

        Assert.Equal([new CommandAction(117, ""), new CommandAction(2, "")], sequence.Steps);
        Assert.Equal(250, sequence.IntervalMs);
    }

    [Fact]
    public void HasSameContent_ComparesStepsAndInterval()
    {
        var sequence = new SequenceAction([new CommandAction(1, ""), new CommandAction(2, "")], 100);

        Assert.True(sequence.HasSameContent(new SequenceAction([new CommandAction(1, ""), new CommandAction(2, "")], 100)));
        Assert.False(sequence.HasSameContent(new SequenceAction([new CommandAction(1, ""), new CommandAction(2, "")], 200)));
        Assert.False(sequence.HasSameContent(new SequenceAction([new CommandAction(1, ""), new CommandAction(3, "")], 100)));
    }
}
