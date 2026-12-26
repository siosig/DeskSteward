using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Overlays;

public enum BackgroundImageAnchor
{
    TopLeft,

    TopRight,

    BottomLeft,

    BottomRight,
}

public sealed record BackgroundImagePosition(
    [property: JsonPropertyName("monitorId"), JsonPropertyOrder(0)]
    string MonitorId,
    [property: JsonPropertyName("anchor"), JsonPropertyOrder(1)]
    BackgroundImageAnchor Anchor,
    [property: JsonPropertyName("offsetX"), JsonPropertyOrder(2)]
    double OffsetX,
    [property: JsonPropertyName("offsetY"), JsonPropertyOrder(3)]
    double OffsetY);
