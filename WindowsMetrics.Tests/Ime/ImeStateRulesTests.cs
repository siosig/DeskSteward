using WindowsMetrics.Models.Ime;

namespace WindowsMetrics.Tests.Ime;

public sealed class ImeStateRulesTests
{
    // ---- SelectQueryWindow ----

    // nint is not among the types xUnit serializes by default (bool/byte/char/decimal/double/float/int/long/sbyte/short/string/
    // uint/ulong/DateTime/DateTimeOffset/Guid/BigInteger/TimeOnly/TimeSpan/Type/Uri/Version/enum, their arrays and null),
    // so passing it directly to [InlineData] breaks the test loader's internal message delivery with
    // "There is at least one object in this array that cannot be serialized", and
    // even the results of unrelated tests go missing from the report (confirmed in the official xunit.net documentation
    // https://xunit.net/docs/getting-started/v3/custom-serialization).
    // Each case therefore receives a serializable long and casts it to nint in the method body.
    [Theory]
    // foregroundWindow, focusWindow, expected
    [InlineData(0x1000L, 0L, 0x1000L)]        // No focus → foreground window
    [InlineData(0x1000L, 0x1000L, 0x1000L)]   // Focus == foreground → foreground window
    [InlineData(0x1000L, 0x2000L, 0x2000L)]   // Focus is another window → focused window
    [InlineData(0L, 0L, 0L)]                  // No foreground window
    public void SelectQueryWindow_MatchesDecisionTable(long foregroundWindow, long focusWindow, long expected)
    {
        nint actual = ImeStateRules.SelectQueryWindow((nint)foregroundWindow, (nint)focusWindow);

        Assert.Equal((nint)expected, actual);
    }

    // ---- InferFromKey ----

    [Fact]
    public void InferFromKey_VkKanji_WhenTrackedOff_InfersOn_WithoutImplyingLanguage()
    {
        ImeKeyInference? result = ImeStateRules.InferFromKey(ImeStateRules.VkKanji, currentTrackedImeState: false);

        Assert.NotNull(result);
        Assert.True(result!.Value.IsImeOn);
        Assert.False(result.Value.ImpliesJapaneseLanguage);
    }

    [Fact]
    public void InferFromKey_VkKanji_WhenTrackedOn_InfersOff_WithoutImplyingLanguage()
    {
        ImeKeyInference? result = ImeStateRules.InferFromKey(ImeStateRules.VkKanji, currentTrackedImeState: true);

        Assert.NotNull(result);
        Assert.False(result!.Value.IsImeOn);
        Assert.False(result.Value.ImpliesJapaneseLanguage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InferFromKey_VkOemEnlw_AlwaysInfersOn_AndImpliesJapanese(bool currentTrackedImeState)
    {
        ImeKeyInference? result = ImeStateRules.InferFromKey(ImeStateRules.VkOemEnlw, currentTrackedImeState);

        Assert.NotNull(result);
        Assert.True(result!.Value.IsImeOn);
        Assert.True(result.Value.ImpliesJapaneseLanguage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InferFromKey_VkImeOn_AlwaysInfersOn_AndImpliesJapanese(bool currentTrackedImeState)
    {
        ImeKeyInference? result = ImeStateRules.InferFromKey(ImeStateRules.VkImeOn, currentTrackedImeState);

        Assert.NotNull(result);
        Assert.True(result!.Value.IsImeOn);
        Assert.True(result.Value.ImpliesJapaneseLanguage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InferFromKey_VkOemAuto_AlwaysInfersOff_AndImpliesJapanese(bool currentTrackedImeState)
    {
        ImeKeyInference? result = ImeStateRules.InferFromKey(ImeStateRules.VkOemAuto, currentTrackedImeState);

        Assert.NotNull(result);
        Assert.False(result!.Value.IsImeOn);
        Assert.True(result.Value.ImpliesJapaneseLanguage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InferFromKey_VkImeOff_AlwaysInfersOff_AndImpliesJapanese(bool currentTrackedImeState)
    {
        ImeKeyInference? result = ImeStateRules.InferFromKey(ImeStateRules.VkImeOff, currentTrackedImeState);

        Assert.NotNull(result);
        Assert.False(result!.Value.IsImeOn);
        Assert.True(result.Value.ImpliesJapaneseLanguage);
    }

    [Theory]
    [InlineData(0x15)] // VK_KANA
    [InlineData(0x1C)] // VK_CONVERT
    [InlineData(0x1D)] // VK_NONCONVERT
    [InlineData(0x41)] // 'A' - an unrelated key
    public void InferFromKey_NonInferenceKeys_ReturnsNull(int vkCode)
    {
        ImeKeyInference? result = ImeStateRules.InferFromKey(vkCode, currentTrackedImeState: false);

        Assert.Null(result);
    }

    // ---- NeedsPixelFallback ----

    [Fact]
    public void NeedsPixelFallback_Japanese_Reliable_ReturnsFalse() => Assert.False(ImeStateRules.NeedsPixelFallback(LanguageType.Japanese, immReliable: true));

    [Fact]
    public void NeedsPixelFallback_Japanese_Unreliable_ReturnsTrue() => Assert.True(ImeStateRules.NeedsPixelFallback(LanguageType.Japanese, immReliable: false));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NeedsPixelFallback_NonJapanese_AlwaysReturnsFalse(bool immReliable) => Assert.False(ImeStateRules.NeedsPixelFallback(LanguageType.English, immReliable));

    // ---- Resolve ----

    [Fact]
    public void Resolve_NonJapaneseLanguage_ReturnsOff_WithNotJapaneseSource()
    {
        ImeResolution result = ImeStateRules.Resolve(
            LanguageType.English, immIsOpen: true, immReliable: true, pixelIsOn: true, trackedImeState: true);

        Assert.False(result.IsImeOn);
        Assert.Equal(ImeStateSource.NotJapanese, result.Source);
    }

    [Fact]
    public void Resolve_ImmReliable_PrefersImmValue_EvenWhenPixelDisagrees()
    {
        // When IMM32 can be read reliably, IMM32 is adopted even if pixelIsOn is the opposite (pixel detection is only an inference).
        ImeResolution result = ImeStateRules.Resolve(
            LanguageType.Japanese, immIsOpen: true, immReliable: true, pixelIsOn: false, trackedImeState: false);

        Assert.True(result.IsImeOn);
        Assert.Equal(ImeStateSource.Imm32, result.Source);
    }

    [Fact]
    public void Resolve_ImmUnreliable_PixelAvailable_UsesPixelValue()
    {
        ImeResolution result = ImeStateRules.Resolve(
            LanguageType.Japanese, immIsOpen: false, immReliable: false, pixelIsOn: true, trackedImeState: false);

        Assert.True(result.IsImeOn);
        Assert.Equal(ImeStateSource.Pixel, result.Source);
    }

    [Fact]
    public void Resolve_ImmUnreliable_PixelNull_FallsBackToTrackedState()
    {
        // When undeterminable, the key inference (tracked state) is kept.
        ImeResolution result = ImeStateRules.Resolve(
            LanguageType.Japanese, immIsOpen: false, immReliable: false, pixelIsOn: null, trackedImeState: true);

        Assert.True(result.IsImeOn);
        Assert.Equal(ImeStateSource.KeyInference, result.Source);
    }

    // ---- ImeResolution.ResyncsTrackedState ----

    [Theory]
    [InlineData(ImeStateSource.Imm32, true)]
    [InlineData(ImeStateSource.Pixel, true)]
    [InlineData(ImeStateSource.KeyInference, false)]
    [InlineData(ImeStateSource.NotJapanese, false)]
    public void ResyncsTrackedState_MatchesSourceReliability(ImeStateSource source, bool expected)
    {
        var resolution = new ImeResolution(IsImeOn: true, Source: source);

        Assert.Equal(expected, resolution.ResyncsTrackedState);
    }

    // ---- ShouldFire ----

    [Fact]
    public void ShouldFire_Stale_AlwaysReturnsFalse() =>
        // A result older than a key pressed during detection is discarded regardless of other conditions.
        Assert.False(ImeStateRules.ShouldFire(stale: true, stateChanged: true, forceUpdate: true, elapsedSinceOptimisticUpdateMs: 999, verificationWindowMs: 200));

    [Fact]
    public void ShouldFire_NotStale_StateChanged_ReturnsTrue() =>
        // Fires when the state has changed.
        Assert.True(ImeStateRules.ShouldFire(stale: false, stateChanged: true, forceUpdate: false, elapsedSinceOptimisticUpdateMs: 0, verificationWindowMs: 200));

    [Fact]
    public void ShouldFire_NotStale_NoChangeNoForce_ReturnsFalse() =>
        // Does not fire without a state change or a forced update.
        Assert.False(ImeStateRules.ShouldFire(stale: false, stateChanged: false, forceUpdate: false, elapsedSinceOptimisticUpdateMs: 999, verificationWindowMs: 200));

    [Fact]
    public void ShouldFire_NotStale_ForceUpdate_WithinOptimisticWindow_ReturnsFalse() =>
        // Does not fire within the verification window of an optimistic update (elapsed < window) when the state matches.
        Assert.False(ImeStateRules.ShouldFire(stale: false, stateChanged: false, forceUpdate: true, elapsedSinceOptimisticUpdateMs: 100, verificationWindowMs: 200));

    [Fact]
    public void ShouldFire_NotStale_ForceUpdate_OutsideOptimisticWindow_ReturnsTrue() =>
        // Fires on forceUpdate once the verification window has passed.
        Assert.True(ImeStateRules.ShouldFire(stale: false, stateChanged: false, forceUpdate: true, elapsedSinceOptimisticUpdateMs: 200, verificationWindowMs: 200));

    // ---- Scenario: the VK_OEM_ENLW inference is kept by verification ----

    [Fact]
    public void Scenario_OemEnlwInference_ConfirmedByReliableImm32_KeepsDisplayShown()
    {
        // VK_OEM_ENLW with tracked state OFF → inferred ON.
        ImeKeyInference? inference = ImeStateRules.InferFromKey(ImeStateRules.VkOemEnlw, currentTrackedImeState: false);
        Assert.NotNull(inference);
        Assert.True(inference!.Value.IsImeOn);

        // When the verification 200ms later reliably reads the same ON from IMM32.
        ImeResolution resolution = ImeStateRules.Resolve(
            LanguageType.Japanese, immIsOpen: true, immReliable: true, pixelIsOn: null, trackedImeState: true);
        Assert.Equal(ImeStateSource.Imm32, resolution.Source);
        Assert.True(resolution.IsImeOn);

        // The state has not changed (the display is kept and no notification occurs).
        bool fire = ImeStateRules.ShouldFire(stale: false, stateChanged: false, forceUpdate: false, elapsedSinceOptimisticUpdateMs: 200, verificationWindowMs: 200);
        Assert.False(fire);
    }

    // ---- Scenario: VK_IME_ON does not hide the display even when undeterminable ----

    [Fact]
    public void Scenario_ImeOnInference_UndeterminedVerification_KeepsInferredDisplay()
    {
        // VK_IME_ON with tracked state OFF → inferred ON.
        ImeKeyInference? inference = ImeStateRules.InferFromKey(ImeStateRules.VkImeOn, currentTrackedImeState: false);
        Assert.NotNull(inference);
        Assert.True(inference!.Value.IsImeOn);
        Assert.True(inference.Value.ImpliesJapaneseLanguage);

        // In the verification 200ms later, both IMM32 and pixel detection are undeterminable.
        ImeResolution resolution = ImeStateRules.Resolve(
            LanguageType.Japanese, immIsOpen: false, immReliable: false, pixelIsOn: null, trackedImeState: true);
        Assert.Equal(ImeStateSource.KeyInference, resolution.Source);
        Assert.True(resolution.IsImeOn);

        // It is undeterminable and the state has not changed, so no notification that hides the display occurs.
        bool fire = ImeStateRules.ShouldFire(stale: false, stateChanged: false, forceUpdate: false, elapsedSinceOptimisticUpdateMs: 200, verificationWindowMs: 200);
        Assert.False(fire);
    }
}
