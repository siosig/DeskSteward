using DeskSteward.Infrastructure.Hotkeys;
using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Tests.Hotkeys.Commands;

public sealed class TextCommandsTests
{
    // Verify only the early-return paths that have no side effects.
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
