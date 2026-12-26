using System.Text.Json.Serialization;
using DeskSteward.Models.Features;

namespace DeskSteward.Infrastructure.Settings;

// Encoder and the custom converters cannot be given as attribute arguments, so FeatureSettingsJson adds them
// to the options that use this context.
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(FeatureSettings))]
internal sealed partial class FeatureSettingsJsonContext : JsonSerializerContext
{
}
