using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WindowsMetrics.Infrastructure.Interop;

// COM interop definitions for Core Audio (IMMDeviceEnumerator → IMMDevice → IAudioEndpointVolume).
// Source of the interfaces: Windows SDK headers mmdeviceapi.h / endpointvolume.h.
// [PreserveSig] is applied to all methods, so the caller checks the HRESULT.
// https://learn.microsoft.com/dotnet/standard/native-interop/comwrappers-source-generation
//
// The vtable slot is the declaration order of the methods. Methods that are never called but precede
// a called method must stay as placeholders.

/// <summary>EDataFlow (mmdeviceapi.h). This implementation uses only Render.</summary>
internal enum EDataFlow
{
    Render = 0,
    Capture = 1,
    All = 2,
}

/// <summary>ERole (mmdeviceapi.h). This implementation uses only Console.</summary>
internal enum ERole
{
    Console = 0,
    Multimedia = 1,
    Communications = 2,
}

/// <summary>
/// IMMDeviceEnumerator (mmdeviceapi.h). Only GetDefaultAudioEndpoint is used.
/// </summary>
[GeneratedComInterface]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
internal partial interface IMMDeviceEnumerator
{
    // vtable slot 0. Unused (placeholder to put GetDefaultAudioEndpoint at slot 1).
    [PreserveSig]
    int EnumAudioEndpoints(EDataFlow dataFlow, uint dwStateMask, out nint ppDevices);

    // vtable slot 1. Gets the IMMDevice of the default playback/recording endpoint.
    [PreserveSig]
    int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out nint ppEndpoint);
}

/// <summary>
/// IMMDevice (mmdeviceapi.h). Only Activate is used.
/// </summary>
[GeneratedComInterface]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
internal partial interface IMMDevice
{
    // vtable slot 0. This implementation always passes 0 (nullptr) for pActivationParams (PROPVARIANT*).
    [PreserveSig]
    int Activate(in Guid iid, uint dwClsCtx, nint pActivationParams, out nint ppInterface);
}

/// <summary>
/// IAudioEndpointVolume (endpointvolume.h). Only SetMasterVolumeLevelScalar /
/// GetMasterVolumeLevelScalar / SetMute / GetMute are used.
/// </summary>
[GeneratedComInterface]
[Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
internal partial interface IAudioEndpointVolume
{
    // vtable slots 0-3, 5, 7-10: unused (placeholders for aligning the positions of subsequent methods).
    [PreserveSig]
    int RegisterControlChangeNotify(nint pNotify);

    [PreserveSig]
    int UnregisterControlChangeNotify(nint pNotify);

    [PreserveSig]
    int GetChannelCount(out uint pnChannelCount);

    [PreserveSig]
    int SetMasterVolumeLevel(float fLevelDB, nint pguidEventContext);

    // vtable slot 4. Sets the master volume as a normalized value (0.0-1.0).
    [PreserveSig]
    int SetMasterVolumeLevelScalar(float fLevel, nint pguidEventContext);

    [PreserveSig]
    int GetMasterVolumeLevel(out float pfLevelDB);

    // vtable slot 6. Gets the master volume as a normalized value (0.0-1.0).
    [PreserveSig]
    int GetMasterVolumeLevelScalar(out float pfLevel);

    [PreserveSig]
    int SetChannelVolumeLevel(uint nChannel, float fLevelDB, nint pguidEventContext);

    [PreserveSig]
    int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, nint pguidEventContext);

    [PreserveSig]
    int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);

    [PreserveSig]
    int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);

    // vtable slot 11. Sets the mute state.
    [PreserveSig]
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, nint pguidEventContext);

    // vtable slot 12. Gets the mute state.
    [PreserveSig]
    int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
}

/// <summary>Coclass CLSID of Core Audio (mmdeviceapi.h).</summary>
internal static class CoreAudioClsids
{
    /// <summary>
    /// MMDeviceEnumerator coclass. Passing this CLSID and
    /// <c>typeof(IMMDeviceEnumerator).GUID</c> to <c>CoCreateInstance</c> gets an IMMDeviceEnumerator.
    /// </summary>
    public static readonly Guid MMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
}
