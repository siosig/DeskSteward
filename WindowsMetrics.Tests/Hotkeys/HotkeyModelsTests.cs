using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys;

/// <summary>Defaults of the hotkey models, so that behavior when an item is missing from the settings does not change.</summary>
public sealed class HotkeyModelsTests
{
    [Fact]
    public void HotkeyEntryDefaultValuesMatchSchema()
    {
        var e = new HotkeyEntry();

        Assert.Equal(string.Empty, e.Note);
        Assert.Equal(0, e.Icon);
        Assert.Equal(0, e.Category);
        Assert.Equal(string.Empty, e.Exe);
        Assert.Equal(string.Empty, e.Args);
        Assert.Equal(string.Empty, e.Dir);
        Assert.Equal(string.Empty, e.Sound);
        Assert.Equal(0, e.Modifiers);
        Assert.Equal(0, e.Vkey);
        Assert.Equal(0, e.ScanCode);
        Assert.Equal(-1, e.Cmd);
        Assert.Equal(0, e.CmdShow);
        Assert.Equal(0, e.Opacity);
        Assert.Equal(1, e.Priority);
        Assert.False(e.Disable);
        Assert.False(e.MultInst);
        Assert.False(e.TrayMenu);
        Assert.False(e.AutoStart);
        Assert.False(e.Ask);
        Assert.False(e.Delay);
        Assert.False(e.Admin);
        Assert.False(e.DistinguishLR);
    }

    [Fact]
    public void HotkeyCategoryDefaultValuesMatchSchema()
    {
        var c = new HotkeyCategory();

        Assert.Equal(12, c.Id);
        Assert.Equal(string.Empty, c.Name);
        Assert.Equal(0, c.DisplayOrder);
        Assert.Equal(string.Empty, c.ColorLabel);
    }

    [Fact]
    public void HotkeyGlobalOptionsDefaultValuesMatchSchema()
    {
        var o = new HotkeyGlobalOptions();

        Assert.Equal(HookMode.Auto, o.HookMode);
        Assert.False(o.DistinguishLeftRightModifiers);
        Assert.NotNull(o.ForegroundExcludeProcesses);
        Assert.Empty(o.ForegroundExcludeProcesses);
        Assert.Equal(0, o.MouseDelayMs);
        Assert.False(o.PlaySoundOnExecution);
    }

    [Fact]
    public void HotkeySettingsDefaultInstanceHasEmptyNonNullLists()
    {
        var s = new HotkeySettings();

        Assert.NotNull(s.Hotkeys);
        Assert.Empty(s.Hotkeys);
        Assert.NotNull(s.Categories);
        Assert.Empty(s.Categories);
        Assert.NotNull(s.GlobalOptions);
        Assert.Equal(HookMode.Auto, s.GlobalOptions.HookMode);
    }

    [Fact]
    public void SetCommands_ThenGetCommands_RoundTripsInOrder()
    {
        var entry = new HotkeyEntry();
        entry.SetCommands([new HotkeyCommand { Cmd = 117 }, new HotkeyCommand { Cmd = 2, Args = "x" }], 500);

        IReadOnlyList<HotkeyCommand> commands = entry.GetCommands();

        Assert.Equal([117, 2], commands.Select(c => c.Cmd));
        Assert.Equal("x", commands[1].Args);
        Assert.Equal(500, entry.Sequence!.IntervalMs);
    }

    [Fact]
    public void GetCommands_ReturnsCopies()
    {
        var entry = new HotkeyEntry();
        entry.SetCommands([new HotkeyCommand { Cmd = 1 }, new HotkeyCommand { Cmd = 2 }], 100);

        foreach (HotkeyCommand command in entry.GetCommands())
        {
            command.Cmd = 99;
        }

        Assert.Equal([1, 2], entry.GetCommands().Select(c => c.Cmd));
    }

    [Fact]
    public void SetCommands_Empty_Throws() =>
        Assert.Throws<ArgumentException>(() => new HotkeyEntry().SetCommands([], 100));

    [Fact]
    public void SetCommands_SingleCommand_ClearsSequence()
    {
        var entry = new HotkeyEntry { Sequence = new CommandSequence() };

        entry.SetCommands([new HotkeyCommand { Cmd = 3 }], 100);

        Assert.Null(entry.Sequence);
        Assert.Equal(3, entry.Cmd);
    }

    [Fact]
    public void CommandSequenceClamp_RemovesNullsTruncatesAndRoundsValues()
    {
        var sequence = new CommandSequence { IntervalMs = -5 };
        sequence.Following.Add(null!);
        sequence.Following.AddRange(Enumerable.Range(0, 60).Select(_ => new HotkeyCommand { Cmd = 1, Args = null! }));

        sequence.Clamp();

        Assert.Equal(CommandSequence.MaxCommands - 1, sequence.Following.Count);
        Assert.All(sequence.Following, c => Assert.Equal(string.Empty, c.Args));
        Assert.Equal(0, sequence.IntervalMs);

        sequence.IntervalMs = 70000;
        sequence.Clamp();
        Assert.Equal(CommandSequence.MaxIntervalMs, sequence.IntervalMs);
    }
}
