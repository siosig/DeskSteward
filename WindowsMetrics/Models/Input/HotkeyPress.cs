namespace WindowsMetrics.Models.Input;

/// <summary>押されたキーと、そのときの修飾キー（<see cref="ModifierFlags"/>）。</summary>
public readonly record struct HotkeyPress(int VirtualKey, int Modifiers);
