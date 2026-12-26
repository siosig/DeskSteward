using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>Keyboard hook mode. The numeric values are kept for compatibility with saved settings.</summary>
public enum HookMode
{
    /// <summary>No hook.</summary>
    None = 0,

    /// <summary>WH_KEYBOARD_LL low-level hook.</summary>
    LowLevel = 1,

    /// <summary>System hotkeys via RegisterHotKey.</summary>
    SystemHotKey = 2,

    /// <summary>Selected automatically according to the situation (default).</summary>
    Auto = 3,
}

/// <summary>
/// Nested type of HotkeySettings.GlobalOptions. Behavior settings common to all hotkey entries.
/// </summary>
public sealed class HotkeyGlobalOptions
{
    /// <summary>Keyboard hook mode. Default Auto.</summary>
    [JsonPropertyName("hookMode")]
    [JsonPropertyOrder(0)]
    public HookMode HookMode { get; set; } = HookMode.Auto;

    /// <summary>Whether to distinguish left and right modifier keys (LCtrl/RCtrl, etc.).</summary>
    [JsonPropertyName("distinguishLeftRightModifiers")]
    [JsonPropertyOrder(1)]
    public bool DistinguishLeftRightModifiers { get; set; } = false;

    /// <summary>Process names excluded from the foreground determination. 0-32 items, each 0-256 characters.</summary>
    [JsonPropertyName("foregroundExcludeProcesses")]
    [JsonPropertyOrder(2)]
    public List<string> ForegroundExcludeProcesses { get; set; } = [];

    /// <summary>Delay of mouse operations (milliseconds). Valid range [0, 1000].</summary>
    [JsonPropertyName("mouseDelayMs")]
    [JsonPropertyOrder(3)]
    public int MouseDelayMs { get; set; } = 0;

    /// <summary>Whether to play a sound when a hotkey is executed.</summary>
    [JsonPropertyName("playSoundOnExecution")]
    [JsonPropertyOrder(4)]
    public bool PlaySoundOnExecution { get; set; } = false;

    public HotkeyGlobalOptions Clone() => new()
    {
        HookMode = HookMode,
        DistinguishLeftRightModifiers = DistinguishLeftRightModifiers,
        ForegroundExcludeProcesses = [.. ForegroundExcludeProcesses],
        MouseDelayMs = MouseDelayMs,
        PlaySoundOnExecution = PlaySoundOnExecution,
    };
}
