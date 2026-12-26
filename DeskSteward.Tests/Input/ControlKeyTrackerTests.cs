using DeskSteward.Models.Input;

namespace DeskSteward.Tests.Input;

// Key codes are literals, not references to the implementation, so that mixed-up constant values are not missed.

public sealed class ControlKeyTrackerTests
{
    private const uint VkLControl = 0xA2; // VK_LCONTROL
    private const uint VkRControl = 0xA3; // VK_RCONTROL
    private const uint VkControl = 0x11;  // VK_CONTROL (generic code that does not distinguish left and right)
    private const uint VkA = 0x41;        // A virtual key other than Ctrl ('A')

    // ---- Initial state ----

    [Fact]
    public void IsDown_Initially_IsFalse()
    {
        var tracker = new ControlKeyTracker();

        Assert.False(tracker.IsDown);
    }

    // ---- Press/release of left, right and generic ----

    [Theory]
    [InlineData(VkLControl)]
    [InlineData(VkRControl)]
    [InlineData(VkControl)]
    public void OnKey_Down_SetsIsDownAndReturnsTrue(uint vkCode)
    {
        var tracker = new ControlKeyTracker();

        bool changed = tracker.OnKey(vkCode, isKeyUp: false);

        Assert.True(changed);
        Assert.True(tracker.IsDown);
    }

    [Theory]
    [InlineData(VkLControl)]
    [InlineData(VkRControl)]
    [InlineData(VkControl)]
    public void OnKey_UpAfterDown_ClearsIsDownAndReturnsTrue(uint vkCode)
    {
        var tracker = new ControlKeyTracker();
        tracker.OnKey(vkCode, isKeyUp: false);

        bool changed = tracker.OnKey(vkCode, isKeyUp: true);

        Assert.True(changed);
        Assert.False(tracker.IsDown);
    }

    // ---- Transitions involving multiple keys ----

    [Fact]
    public void OnKey_ReleasingOneOfTwoHeldKeys_KeepsIsDownTrueAndReturnsFalse()
    {
        var tracker = new ControlKeyTracker();
        tracker.OnKey(VkLControl, isKeyUp: false);
        tracker.OnKey(VkRControl, isKeyUp: false);

        bool changed = tracker.OnKey(VkLControl, isKeyUp: true);

        Assert.False(changed);
        Assert.True(tracker.IsDown);
    }

    [Fact]
    public void OnKey_ReleasingSecondOfTwoHeldKeys_ClearsIsDownAndReturnsTrue()
    {
        var tracker = new ControlKeyTracker();
        tracker.OnKey(VkLControl, isKeyUp: false);
        tracker.OnKey(VkRControl, isKeyUp: false);
        tracker.OnKey(VkLControl, isKeyUp: true);

        bool changed = tracker.OnKey(VkRControl, isKeyUp: true);

        Assert.True(changed);
        Assert.False(tracker.IsDown);
    }

    // ---- Auto-repeat (consecutive key-down notifications for the same key) ----

    [Fact]
    public void OnKey_AutoRepeatSameKeyDown_SecondCallReturnsFalse()
    {
        var tracker = new ControlKeyTracker();
        bool first = tracker.OnKey(VkLControl, isKeyUp: false);

        bool second = tracker.OnKey(VkLControl, isKeyUp: false);

        Assert.True(first);
        Assert.False(second);
        Assert.True(tracker.IsDown);
    }

    // ---- Release-only input (isKeyUp: true when never pressed) ----

    [Theory]
    [InlineData(VkLControl)]
    [InlineData(VkRControl)]
    [InlineData(VkControl)]
    public void OnKey_ReleaseWithoutPriorPress_DoesNotTransition(uint vkCode)
    {
        var tracker = new ControlKeyTracker();

        bool changed = tracker.OnKey(vkCode, isKeyUp: true);

        Assert.False(changed);
        Assert.False(tracker.IsDown);
    }

    // ---- Virtual keys other than Ctrl ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnKey_NonControlKey_OnFreshTracker_AlwaysReturnsFalseAndLeavesIsDownFalse(bool isKeyUp)
    {
        var tracker = new ControlKeyTracker();

        bool changed = tracker.OnKey(VkA, isKeyUp);

        Assert.False(changed);
        Assert.False(tracker.IsDown);
    }

    [Fact]
    public void OnKey_NonControlKey_WhileControlHeld_DoesNotAffectIsDown()
    {
        var tracker = new ControlKeyTracker();
        tracker.OnKey(VkLControl, isKeyUp: false);

        bool changed = tracker.OnKey(VkA, isKeyUp: false);

        Assert.False(changed);
        Assert.True(tracker.IsDown);
    }

    // ---- Reset ----

    [Fact]
    public void Reset_WhenNotPressed_LeavesIsDownFalse()
    {
        var tracker = new ControlKeyTracker();

        tracker.Reset();

        Assert.False(tracker.IsDown);
    }

    [Fact]
    public void Reset_WhilePressed_ClearsIsDown()
    {
        var tracker = new ControlKeyTracker();
        tracker.OnKey(VkLControl, isKeyUp: false);
        tracker.OnKey(VkControl, isKeyUp: false);

        tracker.Reset();

        Assert.False(tracker.IsDown);
    }

    [Fact]
    public void OnKey_DownAfterReset_ReturnsTrueAgain()
    {
        var tracker = new ControlKeyTracker();
        tracker.OnKey(VkLControl, isKeyUp: false);
        tracker.Reset();

        bool changed = tracker.OnKey(VkLControl, isKeyUp: false);

        Assert.True(changed);
        Assert.True(tracker.IsDown);
    }
}
