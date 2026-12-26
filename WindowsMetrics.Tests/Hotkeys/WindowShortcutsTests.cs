using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys;

/// <summary>Unit tests for the key sequences of window operation shortcuts (internal commands 230 to 235).</summary>
public sealed class WindowShortcutsTests
{
    private const ushort Shift = 0x10;
    private const ushort LControl = 0xA2;
    private const ushort LAlt = 0xA4;
    private const ushort LWin = 0x5B;
    private const ushort Left = 0x25;
    private const ushort Up = 0x26;
    private const ushort Right = 0x27;
    private const ushort Down = 0x28;
    private const ushort LShift = 0xA0;

    [Theory]
    [InlineData(230, new ushort[] { LWin, Shift, Right })]
    [InlineData(231, new ushort[] { LWin, Shift, Left })]
    [InlineData(232, new ushort[] { LWin, Left })]
    [InlineData(233, new ushort[] { LWin, Right })]
    [InlineData(234, new ushort[] { LWin, Down })]
    [InlineData(235, new ushort[] { LWin, Shift, Up })]
    public void ShortcutFor_ReturnsWindowsStandardKeys(int id, ushort[] expected) => Assert.Equal(expected, WindowShortcuts.ShortcutFor(id));

    [Theory]
    [InlineData(229)]
    [InlineData(236)]
    public void ShortcutFor_OtherId_ReturnsNull(int id) => Assert.Null(WindowShortcuts.ShortcutFor(id));

    [Fact]
    public void BuildKeyStrokes_ReleasesHeldModifiersBeforePressingShortcut()
    {
        IReadOnlyList<KeyStroke> strokes =
            WindowShortcuts.BuildKeyStrokes([LControl, LAlt, LShift], [LWin, Left]);

        Assert.Equal(
            [
                new KeyStroke(LControl, IsKeyUp: true, IsExtended: false),
                new KeyStroke(LAlt, IsKeyUp: true, IsExtended: false),
                new KeyStroke(LShift, IsKeyUp: true, IsExtended: false),
                new KeyStroke(LWin, IsKeyUp: false, IsExtended: true),
                new KeyStroke(Left, IsKeyUp: false, IsExtended: true),
                new KeyStroke(Left, IsKeyUp: true, IsExtended: true),
                new KeyStroke(LWin, IsKeyUp: true, IsExtended: true),
            ],
            strokes);
    }
}
