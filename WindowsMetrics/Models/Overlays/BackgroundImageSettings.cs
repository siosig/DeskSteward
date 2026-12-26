using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Overlays;

public sealed class BackgroundImageSettings
{
    [JsonPropertyName("isVisible")]
    [JsonPropertyOrder(0)]
    public bool IsVisible { get; set; }

    [JsonPropertyName("size")]
    [JsonPropertyOrder(1)]
    public double Size { get; set; } = BackgroundImageLayout.DefaultLogicalSize;

    [JsonPropertyName("opacity")]
    [JsonPropertyOrder(2)]
    public double Opacity { get; set; } = 1.0;

    [JsonPropertyName("imagePath")]
    [JsonPropertyOrder(3)]
    public string ImagePath { get; set; } = string.Empty;

    [JsonPropertyName("position")]
    [JsonPropertyOrder(4)]
    public BackgroundImagePosition? Position { get; set; }

    // A shallow copy is a deep copy here: every reference member (string, position record) is immutable.
    public BackgroundImageSettings Clone() => (BackgroundImageSettings)MemberwiseClone();
}
