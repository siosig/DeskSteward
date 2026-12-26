using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Hotkeys;

namespace WindowsMetrics.Infrastructure.Hotkeys;

using Clipboard = System.Windows.Forms.Clipboard;
using TextDataFormat = System.Windows.Forms.TextDataFormat;

/// <summary>キー操作のマクロの実行と、クリップボードへの文字列の設定。</summary>
public sealed class TextCommands : ITextCommands
{
    // https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-keybdinput
    private const uint KeyEventUnicode = 0x0004;
    private const ushort VkControl = 0x11;
    private const ushort VkV = 'V';

    // 共通と左右の Shift・Ctrl・Alt と、左右の Win。
    private static readonly ushort[] ModifierKeys =
        [0x11, 0xA2, 0xA3, 0x10, 0xA0, 0xA1, 0x12, 0xA4, 0xA5, 0x5B, 0x5C];

    public CommandError? ExecuteMacro(string macro)
    {
        if (string.IsNullOrEmpty(macro))
        {
            return CommandError.InvalidCommand;
        }

        KeyMacro plan = KeyMacro.Parse(macro);
        if (plan.Segments.Count == 0)
        {
            return null;
        }

        for (int repeat = 0; repeat < plan.RepeatCount; repeat++)
        {
            foreach (MacroSegment segment in plan.Segments)
            {
                if (segment.Strokes.Count > 0 && Send([.. segment.Strokes.Select(ToInput)]) == 0)
                {
                    ReleaseHeldModifiers();
                    return CommandError.ApiCallFailed;
                }

                if (segment.DelayAfterMs > 0)
                {
                    Thread.Sleep(segment.DelayAfterMs);
                }
            }
        }

        ReleaseHeldModifiers();
        return null;
    }

    public CommandError? PasteText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return CommandError.InvalidCommand;
        }

        if (SetClipboardText(text) is CommandError error)
        {
            return error;
        }

        Send(
        [
            CreateKeyInput(VkControl, 0),
            CreateKeyInput(VkV, 0),
            CreateKeyInput(VkV, NativeConstants.KEYEVENTF_KEYUP),
            CreateKeyInput(VkControl, NativeConstants.KEYEVENTF_KEYUP),
        ]);
        return null;
    }

    public CommandError? SetClipboardText(string text)
    {
        try
        {
            // SetText は空文字を受け付けないので、空なら消す。
            if (text.Length == 0)
            {
                Clipboard.Clear();
            }
            else
            {
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
            }

            return null;
        }
        catch (ExternalException)
        {
            return CommandError.ApiCallFailed;
        }
        catch (ThreadStateException)
        {
            return CommandError.ApiCallFailed;
        }
    }

    private static INPUT ToInput(MacroStroke stroke)
    {
        uint flags = stroke.IsKeyUp ? NativeConstants.KEYEVENTF_KEYUP : 0;
        return stroke.VirtualKey == 0
            ? CreateKeyInput(0, flags | KeyEventUnicode, stroke.Character)
            : CreateKeyInput(stroke.VirtualKey, flags);
    }

    private static INPUT CreateKeyInput(ushort vk, uint flags, ushort scan = 0) => new()
    {
        Type = NativeConstants.INPUT_KEYBOARD,
        U = new InputUnion { Ki = new KEYBDINPUT { Vk = vk, Scan = scan, Flags = flags } },
    };

    private static uint Send(INPUT[] inputs) =>
        NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());

    // キーが押されたまま残らないように離す。
    private static void ReleaseHeldModifiers()
    {
        INPUT[] releases =
        [
            .. ModifierKeys
                .Where(vk => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0)
                .Select(vk => CreateKeyInput(vk, NativeConstants.KEYEVENTF_KEYUP)),
        ];
        if (releases.Length > 0)
        {
            Send(releases);
        }
    }
}
