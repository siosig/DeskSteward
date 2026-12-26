using System.Runtime.InteropServices;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Infrastructure.Hotkeys;

/// <summary>Sends the standard Windows shortcuts for window operations (IDs 230-235).</summary>
public sealed class WindowShortcutCommands : IWindowShortcutCommands
{
    // Left/right-specific modifier keys (VK_LSHIFT to VK_RMENU, and VK_LWIN and VK_RWIN).
    private static readonly ushort[] ModifierKeys =
        [0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C];

    public CommandError? Execute(int cmdId)
    {
        ushort[]? shortcut = WindowShortcuts.ShortcutFor(cmdId);
        return shortcut is null ? CommandError.InvalidCommand : Send(shortcut);
    }

    /// <summary>Releases any held modifier keys, then sends the shortcut with <c>SendInput</c>.</summary>
    internal static CommandError? Send(params ushort[] shortcut)
    {
        ushort[] held = [.. ModifierKeys.Where(vk => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0)];
        INPUT[] inputs = [.. WindowShortcuts.BuildKeyStrokes(held, shortcut).Select(ToInput)];
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        return sent == inputs.Length ? null : CommandError.ApiCallFailed;
    }

    private static INPUT ToInput(KeyStroke stroke) => new()
    {
        Type = NativeConstants.INPUT_KEYBOARD,
        U = new InputUnion
        {
            Ki = new KEYBDINPUT
            {
                Vk = stroke.Vk,
                Flags = (stroke.IsKeyUp ? NativeConstants.KEYEVENTF_KEYUP : 0)
                    | (stroke.IsExtended ? NativeConstants.KEYEVENTF_EXTENDEDKEY : 0),
            },
        },
    };
}
