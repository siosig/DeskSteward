using DeskSteward.Infrastructure.Input;
using DeskSteward.Models.Input;

namespace DeskSteward.Tests.Input;

// Installs a real hook. Detecting real key input needs synthetic input, so the decision is verified by calling HandleKey directly.
[Collection("OsState")]
public sealed class KeyboardHookTests
{
    [Fact]
    public void Acquire_ThenDispose_StartsAndStopsTheHook()
    {
        var hook = new KeyboardHook();

        using (IDisposable? lease = hook.Acquire())
        {
            Assert.NotNull(lease);
            Assert.True(hook.IsRunning);
        }

        Assert.False(hook.IsRunning);
    }

    [Fact]
    public void Acquire_Twice_KeepsRunningUntilTheLastLeaseIsDisposed()
    {
        var hook = new KeyboardHook();
        IDisposable? first = hook.Acquire();
        IDisposable? second = hook.Acquire();
        Assert.NotNull(first);
        Assert.NotNull(second);

        first.Dispose();
        first.Dispose();
        Assert.True(hook.IsRunning);

        second.Dispose();
        Assert.False(hook.IsRunning);
    }

    [Fact]
    public void Acquire_AfterRelease_StartsAgain()
    {
        var hook = new KeyboardHook();
        for (int i = 0; i < 3; i++)
        {
            IDisposable? lease = hook.Acquire();
            Assert.NotNull(lease);
            Assert.True(hook.IsRunning);
            lease.Dispose();
            Assert.False(hook.IsRunning);
        }
    }

    [Theory]
    [InlineData(0x10u)]
    [InlineData(0x11u)]
    [InlineData(0x12u)]
    [InlineData(0x5Bu)]
    [InlineData(0x5Cu)]
    [InlineData(0xA0u)]
    [InlineData(0xA1u)]
    [InlineData(0xA2u)]
    [InlineData(0xA3u)]
    [InlineData(0xA4u)]
    [InlineData(0xA5u)]
    public void HandleKey_ModifierKeyDown_DoesNotNotifyKeyDown(uint vkCode)
    {
        var hook = new KeyboardHook();
        var presses = new List<HotkeyPress>();
        hook.SetKeyDownCallback(presses.Add);

        hook.HandleKey(vkCode, isKeyUp: false);

        Assert.Empty(presses);
    }

    [Fact]
    public void HandleKey_OtherKey_NotifiesEveryKeyDownIncludingRepeat()
    {
        var hook = new KeyboardHook();
        var keys = new List<int>();
        hook.SetKeyDownCallback(press => keys.Add(press.VirtualKey));

        hook.HandleKey(0x41, isKeyUp: false);
        hook.HandleKey(0x41, isKeyUp: false);
        hook.HandleKey(0x41, isKeyUp: true);

        Assert.Equal([0x41, 0x41], keys);
    }

    [Fact]
    public void HandleKey_ImeAndControlKeys_NotifyTheirCallbacks()
    {
        var hook = new KeyboardHook();
        var imeKeys = new List<int>();
        var controlStates = new List<bool>();
        hook.SetImeKeyCallback(imeKeys.Add);
        hook.SetControlKeyCallback(controlStates.Add);

        hook.HandleKey(0x1C, isKeyUp: false);
        hook.HandleKey(0x1C, isKeyUp: true);
        hook.HandleKey(0xA2, isKeyUp: false);
        hook.HandleKey(0xA2, isKeyUp: true);

        Assert.Equal([0x1C], imeKeys);
        Assert.Equal([true, false], controlStates);
    }
}
