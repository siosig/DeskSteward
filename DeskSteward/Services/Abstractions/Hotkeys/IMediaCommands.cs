using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Services.Abstractions.Hotkeys;

public interface IMediaCommands
{
    CommandError? EjectCD(string param);

    CommandError? CloseCD(string param);

    CommandError? PlayPauseCd();

    CommandError? NextTrack();

    CommandError? StopMedia();

    CommandError? PrevTrack();

    CommandError? PlayPause();
}
