using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.StartupApps;

public enum WindowShowState
{
    Normal = 0,
    Maximized = 1,
    Minimized = 2,
}

public sealed record WindowPlacement
{
    // Virtual desktop number from the left, starting at 1. 0 means the desktop is not moved.
    [JsonPropertyName("desktop")]
    [JsonPropertyOrder(0)]
    public int Desktop { get; init; }

    // Physical pixels. For maximized or minimized windows, the restored rectangle.
    [JsonPropertyName("x")]
    [JsonPropertyOrder(1)]
    public int X { get; init; }

    [JsonPropertyName("y")]
    [JsonPropertyOrder(2)]
    public int Y { get; init; }

    [JsonPropertyName("width")]
    [JsonPropertyOrder(3)]
    public int Width { get; init; }

    [JsonPropertyName("height")]
    [JsonPropertyOrder(4)]
    public int Height { get; init; }

    [JsonPropertyName("state")]
    [JsonPropertyOrder(5)]
    public WindowShowState State { get; init; }

    [JsonIgnore]
    public Rectangle Bounds => new(X, Y, Width, Height);
}
