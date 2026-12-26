namespace WindowsMetrics.Models.Hotkeys;

/// <summary>One key operation passed to <c>SendInput</c>.</summary>
/// <param name="Vk">Virtual key code.</param>
/// <param name="IsKeyUp">true = key up.</param>
/// <param name="IsExtended">true = extended key (<c>KEYEVENTF_EXTENDEDKEY</c>).</param>
public readonly record struct KeyStroke(ushort Vk, bool IsKeyUp, bool IsExtended);

/// <summary>Builds the key sequences of the standard Windows window operation shortcuts (internal command IDs 230-235).</summary>
public static class WindowShortcuts
{
    private const ushort VkShift = 0x10;
    private const ushort VkLeft = 0x25;
    private const ushort VkUp = 0x26;
    private const ushort VkRight = 0x27;
    private const ushort VkDown = 0x28;
    private const ushort VkLWin = 0x5B;
    private const ushort VkRWin = 0x5C;
    private const ushort VkRControl = 0xA3;
    private const ushort VkRMenu = 0xA5;

    /// <summary>Returns the shortcut for the command ID in press order. Null for IDs not covered.</summary>
    public static ushort[]? ShortcutFor(int cmdId) => cmdId switch
    {
        230 => [VkLWin, VkShift, VkRight], // Move to next monitor
        231 => [VkLWin, VkShift, VkLeft],  // Move to previous monitor
        232 => [VkLWin, VkLeft],           // Snap to left half
        233 => [VkLWin, VkRight],          // Snap to right half
        234 => [VkLWin, VkDown],           // Restore/minimize
        235 => [VkLWin, VkShift, VkUp],    // Maximize vertically
        _ => null,
    };

    /// <summary>Builds the key sequence that releases the held modifier keys and then presses and releases the shortcut.</summary>
    public static IReadOnlyList<KeyStroke> BuildKeyStrokes(IReadOnlyList<ushort> heldModifiers, IReadOnlyList<ushort> shortcut)
    {
        List<KeyStroke> strokes = [with(capacity: heldModifiers.Count + (shortcut.Count * 2))];
        foreach (ushort vk in heldModifiers)
        {
            strokes.Add(new KeyStroke(vk, IsKeyUp: true, IsExtendedKey(vk)));
        }

        foreach (ushort vk in shortcut)
        {
            strokes.Add(new KeyStroke(vk, IsKeyUp: false, IsExtendedKey(vk)));
        }

        for (int i = shortcut.Count - 1; i >= 0; i--)
        {
            strokes.Add(new KeyStroke(shortcut[i], IsKeyUp: true, IsExtendedKey(shortcut[i])));
        }

        return strokes;
    }

    // Arrow keys are sent as extended keys. Without the extended flag they are treated as the numeric keypad arrows,
    // and the combination with Shift breaks when NumLock is ON.
    // https://learn.microsoft.com/windows/win32/inputdev/about-keyboard-input#extended-key-flag
    private static bool IsExtendedKey(ushort vk) =>
        vk is VkLeft or VkUp or VkRight or VkDown or VkLWin or VkRWin or VkRControl or VkRMenu;
}
