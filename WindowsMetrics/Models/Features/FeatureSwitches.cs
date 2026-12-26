using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Features;

/// <summary>On/off switches of the features that run by themselves. All off by default.</summary>
public sealed class FeatureSwitches
{
    [JsonPropertyName("processPriority")]
    [JsonPropertyOrder(0)]
    public bool ProcessPriority { get; set; }

    [JsonPropertyName("desktopPins")]
    [JsonPropertyOrder(1)]
    public bool DesktopPins { get; set; }

    [JsonPropertyName("startupApps")]
    [JsonPropertyOrder(2)]
    public bool StartupApps { get; set; }

    [JsonPropertyName("hotkeys")]
    [JsonPropertyOrder(3)]
    public bool Hotkeys { get; set; }

    public FeatureSwitches Clone() => (FeatureSwitches)MemberwiseClone();
}
