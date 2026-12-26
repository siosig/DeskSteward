using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>One internal command (ID and arguments).</summary>
public sealed record HotkeyCommand
{
    [JsonPropertyName("cmd")]
    [JsonPropertyOrder(0)]
    public int Cmd { get; set; } = -1;

    [JsonPropertyName("args")]
    [JsonPropertyOrder(1)]
    public string Args { get; set; } = string.Empty;
}
