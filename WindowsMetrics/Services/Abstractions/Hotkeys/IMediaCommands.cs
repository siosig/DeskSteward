using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Services.Abstractions.Hotkeys;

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
