using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface ICommandExecutor
{
    CommandError? Execute(int id, string args);
}
