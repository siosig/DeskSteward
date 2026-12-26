using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface ITextCommands
{
    CommandError? ExecuteMacro(string macro);

    CommandError? PasteText(string text);

    CommandError? SetClipboardText(string text);
}
