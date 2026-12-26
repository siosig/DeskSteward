using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Hotkeys;

namespace WindowsMetrics.Infrastructure.Hotkeys;

/// <summary>既定の再生デバイスの主音量とミュートを Core Audio で操作する。</summary>
public sealed partial class VolumeCommands : IVolumeCommands
{
    // イベントの発生元は区別しないので NULL ポインターを渡す。
    private const nint NoEventContext = 0;

    // CLSCTX_ALL と COINIT_APARTMENTTHREADED（combaseapi.h / objbase.h）。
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

    /// <summary><c>M</c>・<c>V+n</c>・<c>V-n</c>・<c>Vn</c> を実行する。それ以外は音声の API を呼ばずに失敗する。</summary>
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

    // 取得した COM オブジェクトは ComWrappers の終了処理で解放される。
    private static IAudioEndpointVolume? GetEndpointVolume()
    {
        try
        {
            // S_OK と S_FALSE のときは CoUninitialize を対で呼ぶ。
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
            // ホットキーの実行経路へ COM の例外を伝えない。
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
