using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Overlays;

public sealed class MouseCursorIndicatorSettings
{
    [JsonPropertyName("isVisible")]
    [JsonPropertyOrder(0)]
    public bool IsVisible { get; set; }

    [JsonPropertyName("size")]
    [JsonPropertyOrder(1)]
    public double Size { get; set; } = 34.0;

    [JsonPropertyName("opacity")]
    [JsonPropertyOrder(2)]
    public double Opacity { get; set; } = 0.9;

    [JsonPropertyName("offsetX")]
    [JsonPropertyOrder(3)]
    public double OffsetX { get; set; } = 15.0;

    [JsonPropertyName("offsetY")]
    [JsonPropertyOrder(4)]
    public double OffsetY { get; set; } = 15.0;

    public MouseCursorIndicatorSettings Clone() => (MouseCursorIndicatorSettings)MemberwiseClone();
}
