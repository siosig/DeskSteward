namespace DeskSteward.Models.Hotkeys;

/// <summary>Key input sent together, and the time to wait after sending it (milliseconds).</summary>
public sealed record MacroSegment(IReadOnlyList<MacroStroke> Strokes, int DelayAfterMs);
