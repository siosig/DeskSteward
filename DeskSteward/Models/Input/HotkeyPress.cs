namespace DeskSteward.Models.Input;

/// <summary>The pressed key and the modifier keys at that time (<see cref="ModifierFlags"/>).</summary>
public readonly record struct HotkeyPress(int VirtualKey, int Modifiers);
