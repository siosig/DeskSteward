using System.Runtime.InteropServices;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Infrastructure.Hotkeys;

/// <summary>Opens and closes the CD tray (MCI) and sends media keys.</summary>
public sealed class MediaCommands : IMediaCommands
{
    public CommandError? EjectCD(string param) => SetDoor(param, "set cdDrive door open");

    public CommandError? CloseCD(string param) => SetDoor(param, "set cdDrive door closed");

    public CommandError? PlayPauseCd() => SendMediaKey(NativeConstants.VK_MEDIA_PLAY_PAUSE);

    public CommandError? NextTrack() => SendMediaKey(NativeConstants.VK_MEDIA_NEXT_TRACK);

    public CommandError? StopMedia() => SendMediaKey(NativeConstants.VK_MEDIA_STOP);

    public CommandError? PrevTrack() => SendMediaKey(NativeConstants.VK_MEDIA_PREV_TRACK);

    public CommandError? PlayPause() => SendMediaKey(NativeConstants.VK_MEDIA_PLAY_PAUSE);

    private static CommandError? SetDoor(string driveLetter, string doorCommand)
    {
        NativeMethods.mciSendStringW(BuildOpenCommand(driveLetter), 0, 0, 0);
        int error = NativeMethods.mciSendStringW(doorCommand, 0, 0, 0);
        NativeMethods.mciSendStringW("close cdDrive", 0, 0, 0);
        return error != 0 ? CommandError.ApiCallFailed : null;
    }

    // Without a drive letter, open the default CD drive (cdaudio).
    private static string BuildOpenCommand(string driveLetter)
    {
        string device = string.IsNullOrEmpty(driveLetter) ? "cdaudio"
            : driveLetter.EndsWith(':') ? driveLetter
            : driveLetter + ":";
        return $"open {device} type cdaudio alias cdDrive";
    }

    private static CommandError? SendMediaKey(int vk)
    {
        INPUT[] inputs =
        [
            new()
            {
                Type = NativeConstants.INPUT_KEYBOARD,
                U = new InputUnion { Ki = new KEYBDINPUT { Vk = (ushort)vk } },
            },
            new()
            {
                Type = NativeConstants.INPUT_KEYBOARD,
                U = new InputUnion { Ki = new KEYBDINPUT { Vk = (ushort)vk, Flags = NativeConstants.KEYEVENTF_KEYUP } },
            },
        ];
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        return sent == 0 ? CommandError.ApiCallFailed : null;
    }
}
