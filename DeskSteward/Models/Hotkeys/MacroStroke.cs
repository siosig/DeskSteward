namespace DeskSteward.Models.Hotkeys;

/// <summary>One key input sent by a macro. If <c>VirtualKey</c> is 0, <c>Character</c> is sent as a Unicode character.</summary>
public readonly record struct MacroStroke(ushort VirtualKey, char Character, bool IsKeyUp);
