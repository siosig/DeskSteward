using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Hotkeys.Services;

/// <summary>Routing of a detected key to execution. Lone modifier keys are filtered by the keyboard hook.</summary>
public sealed class InputRouterTests
{
    private readonly List<string> _log = [];
    private readonly HotkeyKeyboardHook _hook = new();

    private HotkeyService StartService(IReadOnlyList<HotkeyEntry> entries)
    {
        var executor = new HotkeyCommandExecutor(_log);
        var service = new HotkeyService(
            _hook,
            new InlineDispatcher(),
            executor,
            new CommandSequenceRunner(executor, new ManualTimeProvider(), action => action()),
            new HotkeyRecordingCommands(_log),
            new HotkeyWindowFinder(_log));
        service.Start(new HotkeySettings { Hotkeys = [.. entries] });
        return service;
    }

    [Fact]
    public void KeyDown_RegularKey_ExecutesMatchingEntry()
    {
        StartService([new HotkeyEntry { Vkey = 'A', Modifiers = 8, Cmd = 200, Args = "x" }]);

        _hook.Press('A', 8);

        Assert.Equal(["Executor.Execute(200,x)"], _log);
    }

    [Fact]
    public void KeyDown_UnmatchedKey_ExecutesNothing()
    {
        StartService([]);

        _hook.Press('Z', 0);

        Assert.Empty(_log);
    }

    [Fact]
    public void KeyDown_DisabledFirstMatch_ExecutesNothing()
    {
        StartService(
        [
            new HotkeyEntry { Vkey = 'A', Cmd = 200, Disable = true },
            new HotkeyEntry { Vkey = 'A', Cmd = 201 },
        ]);

        _hook.Press('A', 0);

        Assert.Empty(_log);
    }
}
