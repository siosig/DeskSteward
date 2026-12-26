using WindowsMetrics.Infrastructure.Hotkeys;
using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys.Commands;

public sealed class TextCommandsTests
{
    // 副作用のない早期リターンの経路だけを確かめる。
    [Fact]
    public void ExecuteMacro_EmptyString_ReturnsInvalidCommandWithoutSendInput()
    {
        CommandError? result = new TextCommands().ExecuteMacro(string.Empty);

        Assert.Equal(CommandError.InvalidCommand, result);
    }

    [Fact]
    public void PasteText_EmptyString_ReturnsInvalidCommandWithoutTouchingClipboard()
    {
        CommandError? result = new TextCommands().PasteText(string.Empty);

        Assert.Equal(CommandError.InvalidCommand, result);
    }
}
