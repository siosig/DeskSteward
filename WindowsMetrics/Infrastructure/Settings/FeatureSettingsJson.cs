using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using WindowsMetrics.Models.Features;

namespace WindowsMetrics.Infrastructure.Settings;

/// <summary>Converts <see cref="FeatureSettings"/> to and from its saved JSON form.</summary>
internal static class FeatureSettingsJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        TypeInfoResolver = FeatureSettingsJsonContext.Default,
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters =
        {
            new DoubleWithPointConverter(),
            new LogLevelConverter(),
            new PriorityLevelConverter(),
            new HookModeConverter(),
            new BackgroundImagePositionConverter(),
            new WindowShowStateConverter(),
        },
    };

    private static JsonTypeInfo<FeatureSettings> TypeInfo =>
        (JsonTypeInfo<FeatureSettings>)Options.GetTypeInfo<FeatureSettings>();

    public static string Serialize(FeatureSettings settings) =>
        JsonSerializer.Serialize(settings, TypeInfo) + "\n";

    public static FeatureSettings Deserialize(string json) =>
        JsonSerializer.Deserialize(json, TypeInfo) ?? throw new JsonException("The settings document is null.");
}
