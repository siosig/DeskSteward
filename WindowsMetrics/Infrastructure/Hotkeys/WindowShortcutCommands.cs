using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Hotkeys;

namespace WindowsMetrics.Infrastructure.Hotkeys;

/// <summary>Windows 標準のウィンドウ操作のショートカット（ID 230〜235）を送る。</summary>
public sealed class WindowShortcutCommands : IWindowShortcutCommands
{
    // 左右を区別する修飾キー（VK_LSHIFT〜VK_RMENU と VK_LWIN・VK_RWIN）。
    private static readonly ushort[] ModifierKeys =
        [0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C];

    public CommandError? Execute(int cmdId)
    {
        ushort[]? shortcut = WindowShortcuts.ShortcutFor(cmdId);
        return shortcut is null ? CommandError.InvalidCommand : Send(shortcut);
    }

    /// <summary>押されたままの修飾キーを離してから、ショートカットを <c>SendInput</c> で送る。</summary>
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
