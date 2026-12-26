namespace WindowsMetrics.Models.Hotkeys;

/// <summary>マクロが送るキー入力 1 件。<c>VirtualKey</c> が 0 なら <c>Character</c> を Unicode の文字として送る。</summary>
public readonly record struct MacroStroke(ushort VirtualKey, char Character, bool IsKeyUp);
