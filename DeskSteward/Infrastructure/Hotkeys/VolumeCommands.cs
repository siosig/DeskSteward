using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Infrastructure.Hotkeys;

/// <summary>Controls the master volume and mute of the default playback device with Core Audio.</summary>
public sealed partial class VolumeCommands : IVolumeCommands
{
    // The event source is not distinguished, so pass a NULL pointer.
    private const nint NoEventContext = 0;

    // CLSCTX_ALL and COINIT_APARTMENTTHREADED (combaseapi.h / objbase.h).
    private const uint ClsctxAll = 0x17;
    private const uint CoinitApartmentThreaded = 0x2;

    // https://learn.microsoft.com/dotnet/standard/native-interop/tutorial-comwrappers
    private static readonly StrategyBasedComWrappers ComWrapperStrategy = new();

    public CommandError? AdjustVolume(float delta)
    {
        IAudioEndpointVolume? volume = GetEndpointVolume();
        if (volume is null || volume.GetMasterVolumeLevelScalar(out float current) < 0)
        {
            return CommandError.ApiCallFailed;
        }

        float level = Math.Clamp(current + delta, 0.0f, 1.0f);
        return volume.SetMasterVolumeLevelScalar(level, NoEventContext) < 0 ? CommandError.ApiCallFailed : null;
    }

    public CommandError? ToggleMute()
    {
        IAudioEndpointVolume? volume = GetEndpointVolume();
        if (volume is null || volume.GetMute(out bool muted) < 0)
        {
            return CommandError.ApiCallFailed;
        }

        return volume.SetMute(!muted, NoEventContext) < 0 ? CommandError.ApiCallFailed : null;
    }

    /// <summary>Runs <c>M</c>, <c>V+n</c>, <c>V-n</c>, and <c>Vn</c>. Anything else fails without calling the audio API.</summary>
    public CommandError? ExecuteVolumeCommand(string param)
    {
        if (param == "M")
        {
            return ToggleMute();
        }

        if (param is null || param.Length < 2 || param[0] != 'V')
        {
            return CommandError.ApiCallFailed;
        }

        char sign = param[1];
        bool relative = sign is '+' or '-';
        if (!CommandArguments.TryReadLeadingInt(param.AsSpan(relative ? 2 : 1), out int percent))
        {
            return CommandError.ApiCallFailed;
        }

        float amount = percent / 100.0f;
        if (relative)
        {
            return AdjustVolume(sign == '+' ? amount : -amount);
        }

        return SetVolume(Math.Clamp(amount, 0.0f, 1.0f));
    }

    private static CommandError? SetVolume(float level)
    {
        IAudioEndpointVolume? volume = GetEndpointVolume();
        if (volume is null)
        {
            return CommandError.ApiCallFailed;
        }

        return volume.SetMasterVolumeLevelScalar(level, NoEventContext) < 0 ? CommandError.ApiCallFailed : null;
    }

    // Acquired COM objects are released by ComWrappers finalization.
    private static IAudioEndpointVolume? GetEndpointVolume()
    {
        try
        {
            // On S_OK and S_FALSE, pair the call with CoUninitialize.
            bool initialized = CoInitializeEx(0, CoinitApartmentThreaded) >= 0;
            try
            {
                int hr = CoCreateInstance(
                    CoreAudioClsids.MMDeviceEnumerator, 0, ClsctxAll, typeof(IMMDeviceEnumerator).GUID, out nint enumeratorPtr);
                if (hr < 0 || enumeratorPtr == 0)
                {
                    return null;
                }

                IMMDeviceEnumerator enumerator = Wrap<IMMDeviceEnumerator>(enumeratorPtr);
                hr = enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Console, out nint devicePtr);
                if (hr < 0 || devicePtr == 0)
                {
                    return null;
                }

                IMMDevice device = Wrap<IMMDevice>(devicePtr);
                hr = device.Activate(typeof(IAudioEndpointVolume).GUID, ClsctxAll, 0, out nint volumePtr);
                return hr < 0 || volumePtr == 0 ? null : Wrap<IAudioEndpointVolume>(volumePtr);
            }
            finally
            {
                if (initialized)
                {
                    CoUninitialize();
                }
            }
        }
        catch (Exception)
        {
            // Do not propagate COM exceptions into the hotkey execution path.
            return null;
        }
    }

    private static T Wrap<T>(nint pointer) =>
        (T)ComWrapperStrategy.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.None);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid rclsid, nint pUnkOuter, uint dwClsContext, in Guid riid, out nint ppv);

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint pvReserved, uint dwCoInit);

    [LibraryImport("ole32.dll")]
    private static partial void CoUninitialize();
}
