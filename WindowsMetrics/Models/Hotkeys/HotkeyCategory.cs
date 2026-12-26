using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>
/// User-defined hotkey category.
/// Fixed categories (ids 0-11) are not persisted and are determined dynamically, so
/// only the user-defined categories with ids 12-39 are handled here.
/// </summary>
public sealed class HotkeyCategory
{
    /// <summary>Category ID. Unique within the valid range [12, 39].</summary>
    [JsonPropertyName("id")]
    [JsonPropertyOrder(0)]
    public int Id { get; set; } = 12;

    /// <summary>Category name. 1-32 characters; whitespace only is prohibited.</summary>
    [JsonPropertyName("name")]
    [JsonPropertyOrder(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Display order. Valid range [0, 999].</summary>
    [JsonPropertyName("displayOrder")]
    [JsonPropertyOrder(2)]
    public int DisplayOrder { get; set; } = 0;

    /// <summary>Display color of the category. "#RRGGBB" format, or an empty string.</summary>
    [JsonPropertyName("colorLabel")]
    [JsonPropertyOrder(3)]
    public string ColorLabel { get; set; } = string.Empty;

    public HotkeyCategory Clone() => new()
    {
        Id = Id,
        Name = Name,
        DisplayOrder = DisplayOrder,
        ColorLabel = ColorLabel,
    };
}
