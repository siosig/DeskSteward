namespace DeskSteward.Models.Weather;

/// <summary>The weather of a region at the time it was fetched.</summary>
public sealed record WeatherReading(
    WeatherRegion Region, WeatherCondition Condition, bool IsDay, double TemperatureCelsius, DateTimeOffset FetchedAt);
