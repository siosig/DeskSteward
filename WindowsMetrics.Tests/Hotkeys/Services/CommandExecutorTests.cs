using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Hotkeys.Services;

public sealed class CommandExecutorTests
{
    private readonly List<string> _log = [];

    private CommandExecutor CreateExecutor()
    {
        var recorder = new HotkeyRecordingCommands(_log);
        return new(recorder.ToCommandSet(), new AppCommands(() => recorder));
    }

    [Theory]
    [InlineData(21)]
    [InlineData(62)]
    [InlineData(68)]
    [InlineData(69)]
    [InlineData(71)]
    [InlineData(72)]
    [InlineData(73)]
    [InlineData(82)]
    [InlineData(92)]
    [InlineData(93)]
    [InlineData(121)]
    [InlineData(199)]
    [InlineData(300)]
    [InlineData(-1)]
    public void Execute_UnassignedOrOutOfRangeId_ReturnsInvalidCommand(int id)
    {
        Assert.Equal(CommandError.InvalidCommand, CreateExecutor().Execute(id, string.Empty));
        Assert.Empty(_log);
    }

    [Theory]
    [InlineData(65)]
    [InlineData(102)]
    [InlineData(115)]
    public void Execute_NoActionId_SucceedsWithoutCalls(int id)
    {
        Assert.Null(CreateExecutor().Execute(id, string.Empty));
        Assert.Empty(_log);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(120, true)]
    [InlineData(200, true)]
    [InlineData(299, true)]
    [InlineData(121, false)]
    [InlineData(300, false)]
    public void IsValidCommandId_Boundaries(int id, bool expected) =>
        Assert.Equal(expected, CommandExecutor.IsValidCommandId(id));

    [Theory]
    [InlineData(220)]
    [InlineData(221)]
    public void Execute_RuleCommandWithoutProcessName_Fails(int id)
    {
        Assert.Equal(CommandError.ApiCallFailed, CreateExecutor().Execute(id, string.Empty));
        Assert.Empty(_log);
    }

    [Theory]
    [InlineData("", 128)]
    [InlineData(null, 128)]
    [InlineData("x", 128)]
    [InlineData("200", 200)]
    [InlineData("64abc", 64)]
    public void Execute_Opacity_ParsesLeadingIntegerOrDefault(string? args, int expected)
    {
        CreateExecutor().Execute(77, args!);

        Assert.Equal([$"Window.SetOpacity({expected})"], _log);
    }

    [Fact]
    public void Execute_WhenCommandThrows_ReturnsApiCallFailed()
    {
        var recorder = new HotkeyRecordingCommands(_log);
        CommandSet commands = recorder.ToCommandSet() with { Power = null! };
        var executor = new CommandExecutor(commands, new AppCommands(() => recorder));

        Assert.Equal(CommandError.ApiCallFailed, executor.Execute(2, string.Empty));
    }
}
