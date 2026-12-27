using System.Text.Json.Serialization;

namespace DeskSteward.Services.Weather;

[JsonSerializable(typeof(ForecastResponse))]
[JsonSerializable(typeof(GeocodingResponse))]
[JsonSerializable(typeof(ReverseGeocodeResponse))]
internal sealed partial class WeatherJsonContext : JsonSerializerContext
{
}
