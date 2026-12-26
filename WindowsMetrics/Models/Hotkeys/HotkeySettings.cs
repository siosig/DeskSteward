using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>All hotkey settings. The upper limits of the lists are applied by the settings owner.</summary>
public sealed class HotkeySettings
{
    [JsonPropertyName("hotkeys")]
    [JsonPropertyOrder(0)]
    public List<HotkeyEntry> Hotkeys { get; set; } = [];

    [JsonPropertyName("categories")]
    [JsonPropertyOrder(1)]
    public List<HotkeyCategory> Categories { get; set; } = [];

    [JsonPropertyName("globalOptions")]
    [JsonPropertyOrder(2)]
    public HotkeyGlobalOptions GlobalOptions { get; set; } = new();

    public HotkeySettings Clone() => new()
    {
        Hotkeys = [.. Hotkeys.Select(entry => entry.Clone())],
        Categories = [.. Categories.Select(category => category.Clone())],
        GlobalOptions = GlobalOptions.Clone(),
    };
}
