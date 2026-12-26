using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

public interface ITextCommands
{
    CommandError? ExecuteMacro(string macro);

    CommandError? PasteText(string text);

    CommandError? SetClipboardText(string text);
}
