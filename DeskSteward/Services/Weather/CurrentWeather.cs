using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Weather;

/// <summary>The current weather at a location.</summary>
public sealed record CurrentWeather(WeatherCondition Condition, bool IsDay, double TemperatureCelsius);
