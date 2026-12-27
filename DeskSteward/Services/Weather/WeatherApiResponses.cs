using System.Text.Json.Serialization;

namespace DeskSteward.Services.Weather;

internal sealed record ForecastResponse(
    [property: JsonPropertyName("current")] ForecastCurrent? Current);

internal sealed record ForecastCurrent(
    [property: JsonPropertyName("temperature_2m")] double? Temperature,
    [property: JsonPropertyName("weather_code")] int? WeatherCode,
    [property: JsonPropertyName("is_day")] int? IsDay);

internal sealed record GeocodingResponse(
    [property: JsonPropertyName("results")] IReadOnlyList<GeocodingResult?>? Results);

internal sealed record GeocodingResult(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("latitude")] double? Latitude,
    [property: JsonPropertyName("longitude")] double? Longitude,
    [property: JsonPropertyName("population")] long? Population,
    [property: JsonPropertyName("country")] string? Country,
    [property: JsonPropertyName("admin1")] string? Admin1,
    [property: JsonPropertyName("admin2")] string? Admin2);

internal sealed record ReverseGeocodeResponse(
    [property: JsonPropertyName("locality")] string? Locality,
    [property: JsonPropertyName("city")] string? City,
    [property: JsonPropertyName("principalSubdivision")] string? PrincipalSubdivision,
    [property: JsonPropertyName("countryName")] string? CountryName);
