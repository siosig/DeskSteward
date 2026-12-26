using System.Globalization;
using WindowsMetrics.Models.Input;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>マクロの文字列を解析した結果。</summary>
public sealed record KeyMacro(int RepeatCount, IReadOnlyList<MacroSegment> Segments)
{
    private const string RepeatTag = "\\rep ";
    private const string SleepTag = "\\sleep ";
    private const int MaxRepeatCount = 100;
    private const int MaxDelayMs = 60000;

    // 名前は大文字小文字を区別する。
    private static readonly Dictionary<string, int> KeyNames = new(StringComparer.Ordinal)
    {
        ["ENTER"] = VirtualKeys.Return,
        ["TAB"] = VirtualKeys.Tab,
        ["ESC"] = VirtualKeys.Escape,
        ["ESCAPE"] = VirtualKeys.Escape,
        ["BACKSPACE"] = VirtualKeys.Back,
        ["DELETE"] = VirtualKeys.Delete,
        ["DEL"] = VirtualKeys.Delete,
        ["INSERT"] = VirtualKeys.Insert,
        ["SPACE"] = VirtualKeys.Space,
        ["HOME"] = VirtualKeys.Home,
        ["END"] = VirtualKeys.End,
        ["PGUP"] = VirtualKeys.Prior,
        ["PGDN"] = VirtualKeys.Next,
        ["UP"] = VirtualKeys.Up,
        ["DOWN"] = VirtualKeys.Down,
        ["LEFT"] = VirtualKeys.Left,
        ["RIGHT"] = VirtualKeys.Right,
        ["F1"] = VirtualKeys.F1,
        ["F2"] = VirtualKeys.F2,
        ["F3"] = VirtualKeys.F3,
        ["F4"] = VirtualKeys.F4,
        ["F5"] = VirtualKeys.F5,
        ["F6"] = VirtualKeys.F6,
        ["F7"] = VirtualKeys.F7,
        ["F8"] = VirtualKeys.F8,
        ["F9"] = VirtualKeys.F9,
        ["F10"] = VirtualKeys.F10,
        ["F11"] = VirtualKeys.F11,
        ["F12"] = VirtualKeys.F12,
        ["F13"] = VirtualKeys.F13,
        ["F14"] = VirtualKeys.F14,
        ["F15"] = VirtualKeys.F15,
        ["F16"] = VirtualKeys.F16,
        ["F17"] = VirtualKeys.F17,
        ["F18"] = VirtualKeys.F18,
        ["F19"] = VirtualKeys.F19,
        ["F20"] = VirtualKeys.F20,
        ["F21"] = VirtualKeys.F21,
        ["F22"] = VirtualKeys.F22,
        ["F23"] = VirtualKeys.F23,
        ["F24"] = VirtualKeys.F24,
        ["WIN"] = VirtualKeys.LWin,
        ["APPS"] = VirtualKeys.Apps,
        ["NUMLOCK"] = VirtualKeys.NumLock,
        ["CAPSLOCK"] = VirtualKeys.CapsLock,
        ["SCROLLLOCK"] = VirtualKeys.Scroll,
        ["PRINTSCREEN"] = VirtualKeys.Snapshot,
        ["PRTSC"] = VirtualKeys.Snapshot,
        ["PAUSE"] = VirtualKeys.Pause,
        ["BREAK"] = VirtualKeys.Pause,
        ["MEDIA_PLAY_PAUSE"] = VirtualKeys.MediaPlayPause,
        ["MEDIA_NEXT"] = VirtualKeys.MediaNextTrack,
        ["MEDIA_PREV"] = VirtualKeys.MediaPrevTrack,
        ["MEDIA_STOP"] = VirtualKeys.MediaStop,
        ["VOL_UP"] = VirtualKeys.VolumeUp,
        ["VOL_DOWN"] = VirtualKeys.VolumeDown,
        ["VOL_MUTE"] = VirtualKeys.VolumeMute,
        ["LAUNCH_MAIL"] = VirtualKeys.LaunchMail,
        ["LAUNCH_APP1"] = VirtualKeys.LaunchApp1,
        ["LAUNCH_APP2"] = VirtualKeys.LaunchApp2,
        ["LAUNCH_MEDIA"] = VirtualKeys.LaunchMediaSelect,
    };

    // 押す順に並べる。離すのは逆順。
    private static readonly (Modifiers Flag, int Key)[] ModifierKeys =
    [
        (Modifiers.Control, VirtualKeys.Control),
        (Modifiers.Alt, VirtualKeys.Menu),
        (Modifiers.Shift, VirtualKeys.Shift),
        (Modifiers.Win, VirtualKeys.LWin),
    ];

    [Flags]
    private enum Modifiers
    {
        None = 0,
        Control = 1,
        Alt = 2,
        Shift = 4,
        Win = 8,
    }

    /// <summary>マクロの文字列を、繰り返しの回数と区間ごとのキー入力に解析する。</summary>
    public static KeyMacro Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        int repeatCount = ReadRepeatCount(ref text);
        List<MacroSegment> segments = [];
        int pos = 0;
        while (pos < text.Length)
        {
            int sleepPos = text.IndexOf(SleepTag, pos, StringComparison.Ordinal);
            if (sleepPos < 0)
            {
                segments.Add(new MacroSegment(ParseStrokes(text[pos..]), 0));
                break;
            }

            // \rep と違い、数字が無くても指定そのものは取り除く。
            int numStart = sleepPos + SleepTag.Length;
            int numEnd = SkipDigits(text, numStart);
            int delay = TryReadDigits(text.AsSpan(numStart, numEnd - numStart), out int ms)
                ? Math.Clamp(ms, 0, MaxDelayMs)
                : 0;
            segments.Add(new MacroSegment(ParseStrokes(text[pos..sleepPos]), delay));
            pos = SkipOneSpace(text, numEnd);
        }

        return new KeyMacro(repeatCount, segments);
    }

    // 数字が無いか int を超える指定は、本文の一部として残す。
    private static int ReadRepeatCount(ref string text)
    {
        if (!text.StartsWith(RepeatTag, StringComparison.Ordinal))
        {
            return 1;
        }

        int numEnd = SkipDigits(text, RepeatTag.Length);
        if (!TryReadDigits(text.AsSpan(RepeatTag.Length, numEnd - RepeatTag.Length), out int count))
        {
            return 1;
        }

        text = text[SkipOneSpace(text, numEnd)..];
        return Math.Clamp(count, 1, MaxRepeatCount);
    }

    private static int SkipDigits(string text, int index)
    {
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        return index;
    }

    private static int SkipOneSpace(string text, int index) =>
        index < text.Length && text[index] == ' ' ? index + 1 : index;

    private static bool TryReadDigits(ReadOnlySpan<char> digits, out int value) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static List<MacroStroke> ParseStrokes(string body)
    {
        List<MacroStroke> strokes = [with(capacity: body.Length * 2)];
        Modifiers pending = Modifiers.None;
        int i = 0;
        while (i < body.Length)
        {
            if (body[i] == '\\' && i + 1 < body.Length)
            {
                i = ReadEscape(strokes, body, i);
                continue;
            }

            int end = body[i] == '{' ? body.IndexOf('}', i + 1) : -1;
            if (end < 0)
            {
                AddElement(strokes, pending, 0, body[i]);
                pending = Modifiers.None;
                i++;
                continue;
            }

            string name = body[(i + 1)..end];
            Modifiers modifier = ToModifier(name);
            if (modifier != Modifiers.None)
            {
                pending |= modifier;
            }
            else if (KeyNames.TryGetValue(name, out int key))
            {
                // 知らない名前では修飾を解除せず、次の要素へ持ち越す。
                AddElement(strokes, pending, key, '\0');
                pending = Modifiers.None;
            }

            i = end + 1;
        }

        return strokes;
    }

    private static Modifiers ToModifier(string name) => name switch
    {
        "CTRL" or "CONTROL" => Modifiers.Control,
        "ALT" => Modifiers.Alt,
        "SHIFT" => Modifiers.Shift,
        "WIN+" or "LWIN+" => Modifiers.Win,
        _ => Modifiers.None,
    };

    // 戻り値は次に読む位置。エスケープした要素には修飾を付けない。
    private static int ReadEscape(List<MacroStroke> strokes, string body, int start)
    {
        char next = body[start + 1];
        if (next is '\\' or '{' or '}')
        {
            AddPress(strokes, 0, next);
            return start + 2;
        }

        if (next is 'n' or 't')
        {
            AddPress(strokes, next == 'n' ? VirtualKeys.Return : VirtualKeys.Tab, '\0');
            return start + 2;
        }

        int end = start + 1;
        while (end < body.Length && (char.IsAsciiLetterOrDigit(body[end]) || body[end] == '_'))
        {
            end++;
        }

        int key = body[(start + 1)..end] switch
        {
            "media_play_pause" => VirtualKeys.MediaPlayPause,
            "media_next" => VirtualKeys.MediaNextTrack,
            "media_prev" => VirtualKeys.MediaPrevTrack,
            "media_stop" => VirtualKeys.MediaStop,
            "launch_mail" => VirtualKeys.LaunchMail,
            "launch_app1" => VirtualKeys.LaunchApp1,
            "launch_app2" => VirtualKeys.LaunchApp2,
            "launch_media" => VirtualKeys.LaunchMediaSelect,
            _ => 0,
        };
        if (key == 0)
        {
            // 知らない名前は \ だけを文字として送り、名前の部分は読み直す。
            AddPress(strokes, 0, '\\');
            return start + 1;
        }

        AddPress(strokes, key, '\0');
        return end;
    }

    private static void AddElement(List<MacroStroke> strokes, Modifiers modifiers, int key, char character)
    {
        foreach ((Modifiers flag, int modifierKey) in ModifierKeys)
        {
            if (modifiers.HasFlag(flag))
            {
                strokes.Add(new MacroStroke((ushort)modifierKey, '\0', IsKeyUp: false));
            }
        }

        AddPress(strokes, key, character);

        for (int i = ModifierKeys.Length - 1; i >= 0; i--)
        {
            if (modifiers.HasFlag(ModifierKeys[i].Flag))
            {
                strokes.Add(new MacroStroke((ushort)ModifierKeys[i].Key, '\0', IsKeyUp: true));
            }
        }
    }

    private static void AddPress(List<MacroStroke> strokes, int key, char character)
    {
        strokes.Add(new MacroStroke((ushort)key, character, IsKeyUp: false));
        strokes.Add(new MacroStroke((ushort)key, character, IsKeyUp: true));
    }
}
