namespace WindowsMetrics.Models.Hotkeys;

/// <summary>まとめて送るキー入力と、送った後に待つ時間（ミリ秒）。</summary>
public sealed record MacroSegment(IReadOnlyList<MacroStroke> Strokes, int DelayAfterMs);
