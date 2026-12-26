namespace WindowsMetrics.Models.Ime;

public enum ImeStateSource
{
    NotJapanese,

    Imm32,

    Pixel,

    KeyInference,
}

public readonly record struct ImeResolution(bool IsImeOn, ImeStateSource Source)
{
    public bool ResyncsTrackedState => Source is ImeStateSource.Imm32 or ImeStateSource.Pixel;
}

public readonly record struct ImeKeyInference(bool IsImeOn, bool ImpliesJapaneseLanguage);

public static class ImeStateRules
{
    // Virtual key values are gathered here rather than as local constants in ImeMonitor, as the single source of truth.
    public const int VkImeOn = 0x16;

    public const int VkKanji = 0x19;

    public const int VkImeOff = 0x1A;

    public const int VkOemAuto = 0xF3;

    public const int VkOemEnlw = 0xF4;

    public static nint SelectQueryWindow(nint foregroundWindow, nint focusWindow) =>
        focusWindow != 0 ? focusWindow : foregroundWindow;

    public static ImeKeyInference? InferFromKey(int vkCode, bool currentTrackedImeState) => vkCode switch
    {
        VkKanji => new ImeKeyInference(IsImeOn: !currentTrackedImeState, ImpliesJapaneseLanguage: false),
        VkOemEnlw => new ImeKeyInference(IsImeOn: true, ImpliesJapaneseLanguage: true),
        VkImeOn => new ImeKeyInference(IsImeOn: true, ImpliesJapaneseLanguage: true),
        VkOemAuto => new ImeKeyInference(IsImeOn: false, ImpliesJapaneseLanguage: true),
        VkImeOff => new ImeKeyInference(IsImeOn: false, ImpliesJapaneseLanguage: true),
        _ => null,
    };

    public static bool NeedsPixelFallback(LanguageType language, bool immReliable) =>
        language == LanguageType.Japanese && !immReliable;

    public static ImeResolution Resolve(
        LanguageType language, bool immIsOpen, bool immReliable, bool? pixelIsOn, bool trackedImeState)
    {
        if (language != LanguageType.Japanese)
        {
            return new ImeResolution(IsImeOn: false, ImeStateSource.NotJapanese);
        }

        if (immReliable)
        {
            return new ImeResolution(immIsOpen, ImeStateSource.Imm32);
        }

        if (pixelIsOn.HasValue)
        {
            return new ImeResolution(pixelIsOn.Value, ImeStateSource.Pixel);
        }

        return new ImeResolution(trackedImeState, ImeStateSource.KeyInference);
    }

    public static bool ShouldFire(
        bool stale, bool stateChanged, bool forceUpdate, long elapsedSinceOptimisticUpdateMs, long verificationWindowMs)
    {
        if (stale)
        {
            return false;
        }

        if (!stateChanged && !forceUpdate)
        {
            return false;
        }

        bool withinOptimisticWindow = elapsedSinceOptimisticUpdateMs < verificationWindowMs;
        if (withinOptimisticWindow && !stateChanged)
        {
            // Within the verification window of the optimistic update and the state matches → do nothing.
            return false;
        }

        return true;
    }
}
