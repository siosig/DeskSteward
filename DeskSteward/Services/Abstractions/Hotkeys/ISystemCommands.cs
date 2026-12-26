using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface ISystemCommands
{
    CommandError? Execute(int cmdId, string param);
}
